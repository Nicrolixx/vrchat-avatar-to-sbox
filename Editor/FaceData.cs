using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>The avatar's face: how it opens its mouth, where its eyes can turn, and what its own player does not see.</summary>
    internal sealed partial class AvatarData
    {
        /// <summary>The blend shape that opens the mouth, for an avatar whose lip sync is a jaw flap. On <see cref="VisemeMesh"/>.</summary>
        public string JawShape;

        private Transform jawBone;
        private object eyeLook;
        private readonly List<Component> headChops = new List<Component>();

        private void ReadLipSync( ExportReport report )
        {
            switch ( Reflect.EnumName( Descriptor, "lipSync", "" ) )
            {
                case "VisemeBlendShape":
                    VisemeMesh = Reflect.Get<SkinnedMeshRenderer>( Descriptor, "VisemeSkinnedMesh" );
                    var shapes = Reflect.Get<string[]>( Descriptor, "VisemeBlendShapes" );
                    if ( VisemeMesh != null && shapes != null && shapes.Length >= VisemeNames.Length ) VisemeShapes = shapes;
                    break;

                case "JawFlapBlendShape":
                    VisemeMesh = Reflect.Get<SkinnedMeshRenderer>( Descriptor, "VisemeSkinnedMesh" );
                    JawShape = Reflect.Get<string>( Descriptor, "MouthOpenBlendShapeName" );
                    if ( VisemeMesh == null || string.IsNullOrEmpty( JawShape ) ) JawShape = null;
                    break;

                case "JawFlapBone":
                    jawBone = Reflect.Get<Transform>( Descriptor, "lipSyncJawBone" );
                    break;

                case "VisemeParameterOnly":
                    report.Info( "The avatar's lip sync is left to its animations, which get the Viseme and Voice parameters." );
                    return;
            }

            if ( VisemeShapes == null && JawShape == null && jawBone == null ) report.Info( "The avatar's lip sync has no blend shape and no jaw bone: its mouth does not move." );
        }

        private void ReadEyeLook( object settings ) => eyeLook = settings;

        private IEnumerable<(string Name, string Field, Transform Bone, bool Left, bool Upper)> Eyelids()
        {
            if ( eyeLook == null || Reflect.EnumName( eyeLook, "eyelidType", "" ) != "Bones" ) yield break;
            foreach ( var upper in new[] { true, false } )
            {
                foreach ( var left in new[] { true, false } )
                {
                    var field = ( upper ? "upper" : "lower" ) + ( left ? "Left" : "Right" ) + "Eyelid";
                    var bone = Reflect.Get<Transform>( eyeLook, field );
                    if ( bone != null ) yield return (field, upper ? "upper" : "lower", bone, left, upper);
                }
            }
        }

        private IEnumerable<Transform> FaceBones()
        {
            yield return jawBone;
            foreach ( var eyelid in Eyelids() ) yield return eyelid.Bone;
            foreach ( var target in HeadChopBones() ) yield return target.Bone;
        }

        private IEnumerable<(Transform Bone, float Scale, string When, Component Component)> HeadChopBones()
        {
            foreach ( var component in headChops )
            {
                if ( !IsActive( component ) ) continue;
                var all = Reflect.Get( component, "globalScaleFactor", 1f );
                foreach ( var target in Reflect.List<object>( component, "targetBones" ) )
                {
                    var bone = Reflect.Get<Transform>( target, "transform" );
                    if ( bone == null || !CanMove( bone ) ) continue;
                    yield return (bone, Reflect.Get( target, "scaleFactor", 1f ) * all, Reflect.EnumName( target, "applyCondition", "AlwaysApply" ), component);
                }
            }
        }

        private static string Q( Quaternion q ) => Num.F( q.x ) + "," + Num.F( q.y ) + "," + Num.F( q.z ) + "," + Num.F( q.w );

        // A rotation nobody set is all zeros
        private static void Turn( JsonText json, string name, ModelData model, Transform bone, object rotations, bool left )
        {
            var local = Reflect.Get( rotations, left ? "left" : "right", default( Quaternion ) );
            var length = Mathf.Sqrt( Quaternion.Dot( local, local ) );
            if ( length < 0.5f ) local = bone.localRotation;
            json.Value( name, Q( BoneSpace.Rotation( model, bone, local.normalized ) ) );
        }

        private void WriteFace( JsonText json, ModelData model )
        {
            json.Value( "JawMorph", model.MorphName( VisemeMesh, JawShape ) ?? "" );
            if ( model.BoneName( jawBone ) != null )
            {
                json.OpenObject( "Jaw" );
                json.Value( "Bone", model.BoneName( jawBone ) );
                json.Value( "Closed", Q( BoneSpace.Rotation( model, jawBone, Reflect.Get( Descriptor, "lipSyncJawClosed", jawBone.localRotation ).normalized ) ) );
                json.Value( "Open", Q( BoneSpace.Rotation( model, jawBone, Reflect.Get( Descriptor, "lipSyncJawOpen", jawBone.localRotation ).normalized ) ) );
                json.Close();
            }

            if ( eyeLook != null )
            {
                var movement = Reflect.Get( eyeLook, "eyeMovement" );
                json.Value( "EyeConfidence", Reflect.Get( movement, "confidence", 0.5f ) );
                json.Value( "EyeExcitement", Reflect.Get( movement, "excitement", 0.5f ) );
            }

            json.OpenArray( "EyeTurns" );
            foreach ( var eye in new[] { LeftEye, RightEye } )
            {
                if ( eyeLook == null || model.BoneName( eye ) == null ) continue;
                json.OpenObject( null );
                json.Value( "Bone", model.BoneName( eye ) );
                foreach ( var way in new[] { "Straight", "Up", "Down", "Left", "Right" } )
                {
                    Turn( json, way, model, eye, Reflect.Get( eyeLook, "eyesLooking" + way ), eye == LeftEye );
                }

                json.Close();
            }

            json.Close();

            json.OpenArray( "Eyelids" );
            foreach ( var eyelid in Eyelids() )
            {
                if ( model.BoneName( eyelid.Bone ) == null ) continue;
                json.OpenObject( null );
                json.Value( "Bone", model.BoneName( eyelid.Bone ) );
                foreach ( var way in new[] { ("Open", "eyelidsDefault"), ("Closed", "eyelidsClosed"), ("Up", "eyelidsLookingUp"), ("Down", "eyelidsLookingDown") } )
                {
                    Turn( json, way.Item1, model, eyelid.Bone, Reflect.Get( Reflect.Get( eyeLook, way.Item2 ), eyelid.Field ), eyelid.Left );
                }

                json.Close();
            }

            json.Close();

            json.OpenArray( "HeadChop" );
            foreach ( var target in HeadChopBones() )
            {
                if ( model.BoneName( target.Bone ) == null ) continue;
                json.OpenObject( null );
                json.Value( "Bone", model.BoneName( target.Bone ) );
                json.Value( "Scale", target.Scale );
                json.Value( "When", target.When );
                json.Value( "Object", model.Objects != null ? model.Objects.IndexOf( target.Component.transform ) : -1 );
                json.Close();
            }

            json.Close();
        }
    }
}
