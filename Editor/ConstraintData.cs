using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;

namespace VRChatToSbox
{
    /// <summary>
    /// The avatar's constraints, VRChat's and Unity's, written as one kind of entry.
    ///
    /// Their numbers stay as they are in Unity: angles in degrees (Euler angles, Unity's order), directions and offsets in
    /// Unity's axes, only the lengths in the game's units. Which of a constraint's axes are held depends on Euler angles, so
    /// the game solves them in Unity's axes.
    /// </summary>
    internal sealed partial class AvatarData
    {
        /// <summary>The avatar's constraints, in the order of its description. Final once <see cref="Note"/> ran.</summary>
        public readonly List<Component> Constraints = new List<Component>();

        private readonly List<Component> allConstraints = new List<Component>();

        internal static bool IsConstraint( Component component ) => component is IConstraint || HasBase( component, "VRCConstraintBase" );

        private static Transform ConstraintTarget( Component constraint )
        {
            var target = constraint is IConstraint ? null : Reflect.Get<Transform>( constraint, "TargetTransform" );
            return target != null ? target : constraint.transform;
        }

        private struct SourceData
        {
            public Transform Transform;
            public float Weight;
            public Vector3 Position;
            public Vector3 Rotation;
        }

        private static List<SourceData> ConstraintSources( Component constraint )
        {
            var sources = new List<SourceData>();
            if ( constraint is IConstraint unity )
            {
                for ( var i = 0; i < unity.sourceCount; i++ )
                {
                    var source = unity.GetSource( i );
                    var data = new SourceData { Transform = source.sourceTransform, Weight = source.weight };
                    if ( constraint is ParentConstraint parent )
                    {
                        data.Position = parent.GetTranslationOffset( i );
                        data.Rotation = parent.GetRotationOffset( i );
                    }

                    sources.Add( data );
                }

                return sources;
            }

            if ( Reflect.Get( constraint, "Sources" ) is System.Collections.IEnumerable items )
            {
                foreach ( var item in items )
                {
                    sources.Add( new SourceData
                    {
                        Transform = Reflect.Get<Transform>( item, "SourceTransform" ),
                        Weight = Reflect.Get( item, "Weight", 1f ),
                        Position = Reflect.Get( item, "ParentPositionOffset", Vector3.zero ),
                        Rotation = Reflect.Get( item, "ParentRotationOffset", Vector3.zero ),
                    } );
                }
            }

            return sources;
        }

        private static Transform ConstraintUp( Component constraint )
        {
            if ( constraint is AimConstraint aim ) return aim.worldUpObject;
            if ( constraint is LookAtConstraint look ) return look.worldUpObject;
            return constraint is IConstraint ? null : Reflect.Get<Transform>( constraint, "WorldUpTransform" );
        }

        private IEnumerable<Transform> ConstraintBones()
        {
            return Constraints.SelectMany( BonesOf );
        }

        /// <summary>The transforms a constraint moves and follows.</summary>
        internal static IEnumerable<Transform> BonesOf( Component constraint )
        {
            yield return ConstraintTarget( constraint );
            yield return ConstraintUp( constraint );
            foreach ( var source in ConstraintSources( constraint ) ) yield return source.Transform;
        }

        // "xz" for an axis mask without y
        private static string Axes( Axis axis )
        {
            return ( ( axis & Axis.X ) != 0 ? "x" : "" ) + ( ( axis & Axis.Y ) != 0 ? "y" : "" ) + ( ( axis & Axis.Z ) != 0 ? "z" : "" );
        }

        private static string Axes( Component constraint, string of )
        {
            return string.Concat( new[] { "X", "Y", "Z" }.Where( a => Reflect.Get( constraint, "Affects" + of + a, true ) ) ).ToLowerInvariant();
        }

        private void WriteConstraints( JsonText json, ModelData model )
        {
            json.OpenArray( "Constraints" );
            foreach ( var constraint in Constraints ) WriteConstraint( json, constraint, model );
            json.Close();
        }

        private void WriteConstraint( JsonText json, Component constraint, ModelData model )
        {
            var target = ConstraintTarget( constraint );
            var parentScale = target.parent != null ? target.parent.lossyScale : Vector3.one;

            json.OpenObject( null );
            var type = constraint.GetType().Name.Replace( "VRC", "" ).Replace( "Constraint", "" );
            json.Value( "Type", type );
            json.Value( "Object", model.Objects != null ? model.Objects.IndexOf( constraint.transform ) : -1 );
            json.Value( "Enabled", IsEnabled( constraint ) );
            json.Value( "Bone", model.BoneName( target ) ?? "" );
            json.Value( "ParentScale", V( parentScale ) );

            if ( constraint is IConstraint unity )
            {
                json.Value( "Weight", unity.weight );
                switch ( constraint )
                {
                    case PositionConstraint c:
                        Position( c.translationAtRest, c.translationOffset, Axes( c.translationAxis ) );
                        break;
                    case RotationConstraint c:
                        Rotation( c.rotationAtRest, c.rotationOffset, Axes( c.rotationAxis ) );
                        break;
                    case ScaleConstraint c:
                        Scale( c.scaleAtRest, c.scaleOffset, Axes( c.scalingAxis ) );
                        break;
                    case ParentConstraint c:
                        Position( c.translationAtRest, Vector3.zero, Axes( c.translationAxis ) );
                        Rotation( c.rotationAtRest, Vector3.zero, Axes( c.rotationAxis ) );
                        break;
                    case AimConstraint c:
                        Rotation( c.rotationAtRest, c.rotationOffset, Axes( c.rotationAxis ) );
                        Aim( c.aimVector, c.upVector, c.worldUpType.ToString(), c.worldUpVector );
                        break;
                    case LookAtConstraint c:
                        Rotation( c.rotationAtRest, c.rotationOffset, "xyz" );
                        Look( c.roll, c.useUpObject );
                        break;
                }
            }
            else
            {
                json.Value( "Weight", Reflect.Get( constraint, "GlobalWeight", 1f ) );
                json.Value( "Local", Reflect.Get( constraint, "SolveInLocalSpace", false ) );
                json.Value( "Freeze", Reflect.Get( constraint, "FreezeToWorld", false ) );
                json.Value( "Rebake", Reflect.Get( constraint, "RebakeOffsetsWhenUnfrozen", false ) );

                if ( type == "Position" || type == "Parent" )
                {
                    Position( Reflect.Get( constraint, "PositionAtRest", Vector3.zero ), Reflect.Get( constraint, "PositionOffset", Vector3.zero ), Axes( constraint, "Position" ) );
                }

                if ( type == "Scale" )
                {
                    Scale( Reflect.Get( constraint, "ScaleAtRest", Vector3.one ), Reflect.Get( constraint, "ScaleOffset", Vector3.one ), Axes( constraint, "Scale" ) );
                }
                else if ( type != "Position" )
                {
                    Rotation( Reflect.Get( constraint, "RotationAtRest", Vector3.zero ), Reflect.Get( constraint, "RotationOffset", Vector3.zero ), Axes( constraint, "Rotation" ) );
                }

                if ( type == "Aim" )
                {
                    Aim( Reflect.Get( constraint, "AimAxis", Vector3.forward ), Reflect.Get( constraint, "UpAxis", Vector3.up ),
                        Reflect.EnumName( constraint, "WorldUp", "SceneUp" ), Reflect.Get( constraint, "WorldUpVector", Vector3.up ) );
                }

                if ( type == "LookAt" ) Look( Reflect.Get( constraint, "Roll", 0f ), Reflect.Get( constraint, "UseUpTransform", false ) );
            }

            json.Value( "UpBone", model.BoneName( ConstraintUp( constraint ) ) ?? "" );

            var local = !( constraint is IConstraint ) && Reflect.Get( constraint, "SolveInLocalSpace", false );
            json.OpenArray( "Sources" );
            foreach ( var source in ConstraintSources( constraint ) )
            {
                json.OpenObject( null );
                json.Value( "Weight", source.Transform != null ? source.Weight : 0f );

                // A source that is not on the avatar (an asset at the origin) does not move: avatars use one to leave a thing in the world
                var bone = model.BoneName( source.Transform );
                json.Value( "Bone", bone ?? "" );
                json.Value( "Avatar", source.Transform == avatar.transform );
                json.Value( "Position", V( BoneSpace.Units( source.Position ) ) );
                json.Value( "Rotation", V( source.Rotation ) );
                json.Value( "Scale", V( bone == null ? Vector3.one : local ? source.Transform.localScale : source.Transform.lossyScale ) );
                json.Value( "ParentScale", V( bone != null && source.Transform.parent != null ? source.Transform.parent.lossyScale : Vector3.one ) );
                json.Close();
            }

            json.Close();
            json.Close();

            void Position( Vector3 rest, Vector3 offset, string axes )
            {
                json.Value( "PositionAtRest", V( BoneSpace.Units( Vector3.Scale( rest, parentScale ) ) ) );
                json.Value( "PositionOffset", V( BoneSpace.Units( Vector3.Scale( offset, parentScale ) ) ) );
                json.Value( "PositionAxes", axes );
            }

            void Rotation( Vector3 rest, Vector3 offset, string axes )
            {
                json.Value( "RotationAtRest", V( rest ) );
                json.Value( "RotationOffset", V( offset ) );
                json.Value( "RotationAxes", axes );
            }

            void Scale( Vector3 rest, Vector3 offset, string axes )
            {
                json.Value( "ScaleAtRest", V( rest ) );
                json.Value( "ScaleOffset", V( offset ) );
                json.Value( "ScaleAxes", axes );
                json.Value( "ScaleExported", V( target.localScale ) );
            }

            void Aim( Vector3 aim, Vector3 up, string worldUp, Vector3 vector )
            {
                json.Value( "AimAxis", V( aim ) );
                json.Value( "UpAxis", V( up ) );
                json.Value( "Up", worldUp );
                json.Value( "UpVector", V( vector ) );
            }

            void Look( float roll, bool useUp )
            {
                json.Value( "Roll", roll );
                json.Value( "UseUpBone", useUp );
            }
        }
    }
}
