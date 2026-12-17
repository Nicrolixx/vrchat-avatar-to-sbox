using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// The FX controller of an avatar and the expression parameters, read once before anything is played: what Unity writes
    /// where no animation does is how the avatar was then.
    /// </summary>
    internal sealed class FxReading
    {
        /// <summary>What VRChat sets by itself, with how it is for an avatar standing still.</summary>
        public static readonly Dictionary<string, float> BuiltIn = new Dictionary<string, float>( StringComparer.Ordinal )
        {
            { "IsLocal", 0f }, { "Viseme", 0f }, { "Voice", 0f }, { "GestureLeft", 0f }, { "GestureRight", 0f },
            { "GestureLeftWeight", 0f }, { "GestureRightWeight", 0f }, { "AngularY", 0f }, { "VelocityX", 0f },
            { "VelocityY", 0f }, { "VelocityZ", 0f }, { "VelocityMagnitude", 0f }, { "Upright", 1f }, { "Grounded", 1f },
            { "Seated", 0f }, { "AFK", 0f }, { "TrackingType", 3f }, { "VRMode", 1f }, { "MuteSelf", 0f },
            { "InStation", 0f }, { "Earmuffs", 0f }, { "IsOnFriendsList", 0f }, { "AvatarVersion", 3f },
            { "ScaleModified", 0f }, { "ScaleFactor", 1f }, { "ScaleFactorInverse", 1f }, { "EyeHeightAsPercent", 0.5f },
            { "IsAnimatorEnabled", 1f }, { "PreviewMode", 0f },
        };

        /// <summary>The ones a game changes while it is played, with the values they take. Null: any.</summary>
        public static readonly Dictionary<string, float[]> Fed = new Dictionary<string, float[]>( StringComparer.Ordinal )
        {
            { "IsLocal", new[] { 0f, 1f } }, { "Viseme", Enumerable.Range( 0, 15 ).Select( i => (float)i ).ToArray() }, { "Voice", null },
            { "GestureLeft", new[] { 0f, 1f, 2f, 3f, 4f, 5f, 6f, 7f } }, { "GestureRight", new[] { 0f, 1f, 2f, 3f, 4f, 5f, 6f, 7f } },
            { "GestureLeftWeight", null }, { "GestureRightWeight", null }, { "AngularY", null }, { "VelocityX", null }, { "VelocityY", null },
            { "VelocityZ", null }, { "VelocityMagnitude", null }, { "Upright", null }, { "Grounded", new[] { 0f, 1f } }, { "Seated", new[] { 0f, 1f } },
            { "InStation", new[] { 0f, 1f } }, { "AFK", new[] { 0f, 1f } }, { "VRMode", new[] { 0f, 1f } }, { "MuteSelf", new[] { 0f, 1f } },
        };

        private static readonly ConditionalWeakTable<GameObject, FxReading> Read = new ConditionalWeakTable<GameObject, FxReading>();

        public RuntimeAnimatorController Controller;
        public FxTargets Targets;
        public FxGraph Graph;
        public Component Descriptor;

        /// <summary>Parameters a build tool sends in turns over a few synced ones: the game sends them as they are.</summary>
        public int Compressed;

        /// <summary>The avatar's FX controller, null when it has none. The first call is the one that looks.</summary>
        public static FxReading Of( GameObject avatar )
        {
            if ( Read.TryGetValue( avatar, out var reading ) ) return reading.Graph != null ? reading : null;

            reading = new FxReading();
            Read.Add( avatar, reading );
            reading.Descriptor = avatar.GetComponents<Component>().FirstOrDefault( c => c != null && c.GetType().Name == "VRCAvatarDescriptor" );
            if ( reading.Descriptor == null ) return null;
            reading.Controller = FxController( reading.Descriptor );
            if ( reading.Controller == null ) return null;

            reading.Targets = new FxTargets( avatar );
            reading.Graph = new FxGraph( reading.Controller, reading.Targets );
            reading.AddExpressions();
            reading.DropCompressor();
            return reading;
        }

        private static RuntimeAnimatorController FxController( Component descriptor )
        {
            if ( !( Reflect.Get( descriptor, "baseAnimationLayers" ) is IEnumerable layers ) ) return null;
            foreach ( var layer in layers )
            {
                if ( layer == null || Reflect.EnumName( layer, "type", "" ) != "FX" ) continue;
                if ( Reflect.Get<bool>( layer, "isDefault" ) ) return null;
                return Reflect.Get( layer, "animatorController" ) as RuntimeAnimatorController;
            }

            return null;
        }

        private void AddExpressions()
        {
            if ( Reflect.Get( Descriptor, "expressionParameters" ) is UnityEngine.Object asset && asset != null && Reflect.Get( asset, "parameters" ) is IEnumerable entries )
            {
                foreach ( var entry in entries )
                {
                    var name = Reflect.Get<string>( entry, "name" );
                    if ( string.IsNullOrEmpty( name ) ) continue;
                    if ( !Graph.Parameters.TryGetValue( name, out var parameter ) )
                    {
                        Graph.Parameters[name] = parameter = new FxParameter { Name = name, Type = ValueType( Reflect.EnumName( entry, "valueType", "Float" ) ) };
                    }

                    parameter.Expression = true;
                    parameter.Default = parameter.Normal( Reflect.Get<float>( entry, "defaultValue" ) );
                    parameter.Saved = Reflect.Get( entry, "saved", false );
                    parameter.Synced = Reflect.Get( entry, "networkSynced", true );
                }
            }

            foreach ( var pair in BuiltIn )
            {
                if ( Graph.Parameters.TryGetValue( pair.Key, out var parameter ) && !parameter.Expression ) parameter.Default = parameter.Normal( pair.Value );
            }

            if ( Graph.Parameters.TryGetValue( "EyeHeightAsMeters", out var height ) ) height.Default = Reflect.Get<Vector3>( Descriptor, "ViewPosition" ).y;
            foreach ( var parameter in Graph.Parameters.Values ) parameter.Values = new HashSet<float> { parameter.Default };
        }

        private static AnimatorControllerParameterType ValueType( string name )
        {
            return name == "Bool" ? AnimatorControllerParameterType.Bool : name == "Int" ? AnimatorControllerParameterType.Int : AnimatorControllerParameterType.Float;
        }

        // VRCFury makes room for more synced parameters than VRChat allows by sending them in turns: the creator's are then
        // written as not synced, and a layer copies them to and from a few that are
        private void DropCompressor()
        {
            foreach ( var layer in Graph.Layers.Where( l => l.Name.EndsWith( "Parameter Compressor", StringComparison.Ordinal ) || l.Name.EndsWith( "Parameter Compressor (Math)", StringComparison.Ordinal ) ).ToArray() )
            {
                foreach ( var driver in layer.States.SelectMany( s => s.Drivers ) )
                {
                    foreach ( var name in new[] { driver.Name, driver.Source } )
                    {
                        if ( string.IsNullOrEmpty( name ) || !Graph.Parameters.TryGetValue( name, out var parameter ) || !parameter.Expression || parameter.Synced ) continue;
                        parameter.Synced = true;
                        Compressed++;
                    }
                }

                Graph.Layers.Remove( layer );
            }
        }
    }
}
