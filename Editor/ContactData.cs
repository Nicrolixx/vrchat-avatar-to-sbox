using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// The avatar's contacts, and the shapes every VRChat avatar has on its head, torso, hands, fingers and feet: those touch
    /// the receivers of others, and the hands push PhysBones.
    /// </summary>
    internal sealed partial class AvatarData
    {
        /// <summary>The avatar's contacts, in the order of its description. Final once <see cref="Note"/> ran.</summary>
        public readonly List<Component> Contacts = new List<Component>();

        private readonly List<Component> allContacts = new List<Component>();

        private sealed class BodyShape
        {
            public string Part;
            public Transform Bone;
            public float Radius;
            public float Height;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
        }

        private readonly List<BodyShape> bodyShapes = new List<BodyShape>();

        // What the descriptor calls each part, the names of the contact tags, and the bone it is on
        private static readonly (string Field, string Part, HumanBodyBones Bone)[] BodyParts =
        {
            ("collider_head", "Head", HumanBodyBones.Head),
            ("collider_torso", "Torso", HumanBodyBones.Chest),
            ("collider_handL", "HandL", HumanBodyBones.LeftHand),
            ("collider_handR", "HandR", HumanBodyBones.RightHand),
            ("collider_footL", "FootL", HumanBodyBones.LeftFoot),
            ("collider_footR", "FootR", HumanBodyBones.RightFoot),
            ("collider_fingerIndexL", "FingerIndexL", HumanBodyBones.LeftIndexDistal),
            ("collider_fingerIndexR", "FingerIndexR", HumanBodyBones.RightIndexDistal),
            ("collider_fingerMiddleL", "FingerMiddleL", HumanBodyBones.LeftMiddleDistal),
            ("collider_fingerMiddleR", "FingerMiddleR", HumanBodyBones.RightMiddleDistal),
            ("collider_fingerRingL", "FingerRingL", HumanBodyBones.LeftRingDistal),
            ("collider_fingerRingR", "FingerRingR", HumanBodyBones.RightRingDistal),
            ("collider_fingerLittleL", "FingerLittleL", HumanBodyBones.LeftLittleDistal),
            ("collider_fingerLittleR", "FingerLittleR", HumanBodyBones.RightLittleDistal),
        };

        private static bool HasAdultTag( Component contact )
        {
            return Reflect.List<string>( contact, "collisionTags" ).Any( ContentFilter.IsAdult ) || ContentFilter.IsAdult( Reflect.Get<string>( contact, "parameter" ) );
        }

        private static Transform ContactRoot( Component contact )
        {
            var root = Reflect.Get<Transform>( contact, "rootTransform" );
            return root != null ? root : contact.transform;
        }

        private IEnumerable<Transform> ContactBones()
        {
            foreach ( var contact in Contacts )
            {
                var root = ContactRoot( contact );
                if ( root != avatar.transform ) yield return root;
            }

            foreach ( var shape in bodyShapes ) yield return shape.Bone;
        }

        private void ReadBodyShapes()
        {
            foreach ( var part in BodyParts )
            {
                var config = Reflect.Get( Descriptor, part.Field );
                if ( config == null || Reflect.EnumName( config, "state", "" ) == "Disabled" ) continue;

                var shape = new BodyShape { Part = part.Part, Bone = Reflect.Get<Transform>( config, "transform" ) };
                if ( shape.Bone != null && shape.Bone.IsUnder( avatar.transform ) )
                {
                    shape.Radius = Reflect.Get( config, "radius", 0f );
                    shape.Height = Reflect.Get( config, "height", 0f );
                    shape.Position = Reflect.Get( config, "position", Vector3.zero );
                    shape.Rotation = Reflect.Get( config, "rotation", Quaternion.identity );
                    if ( Mathf.Abs( Quaternion.Dot( shape.Rotation, shape.Rotation ) - 1f ) > 0.1f ) shape.Rotation = Quaternion.identity;
                }
                else if ( !Humanoid.TryGetValue( part.Bone, out shape.Bone ) )
                {
                    continue;
                }

                if ( shape.Radius <= 0f ) Guess( shape, part.Bone );
                bodyShapes.Add( shape );
            }
        }

        // An avatar whose shapes were never worked out by the SDK's inspector: from the bones, in the bone's own space
        private void Guess( BodyShape shape, HumanBodyBones bone )
        {
            var scale = Mathf.Max( 1e-4f, WorldScale( shape.Bone ) );
            var up = ViewPosition.y > 0.1f ? ViewPosition.y : 1.5f;
            var size = shape.Part == "Head" ? 0.07f : shape.Part == "Torso" ? 0.09f : shape.Part.StartsWith( "Finger" ) ? 0.008f : 0.035f;
            shape.Radius = up * size / scale;
            if ( shape.Part == "Head" ) shape.Position = shape.Bone.InverseTransformVector( Vector3.up * up * 0.06f );
        }

        private void WriteContacts( JsonText json, ModelData model )
        {
            json.OpenArray( "Contacts" );
            foreach ( var contact in Contacts )
            {
                var root = ContactRoot( contact );
                var receiver = HasBase( contact, "ContactReceiver" );

                json.OpenObject( null );
                json.Value( "Receiver", receiver );
                json.Value( "Object", model.Objects != null ? model.Objects.IndexOf( contact.transform ) : -1 );
                json.Value( "Enabled", IsEnabled( contact ) );
                json.Value( "LocalOnly", Reflect.Get( contact, "localOnly", false ) );
                json.Value( "Shape", Reflect.EnumName( contact, "shapeType", "Sphere" ) );
                Shape( json, model, root, Reflect.Get( contact, "radius", 0.5f ), Reflect.Get( contact, "height", 2f ), Reflect.Get( contact, "size", Vector3.one ),
                    Reflect.Get( contact, "position", Vector3.zero ), Reflect.Get( contact, "rotation", Quaternion.identity ) );
                json.Strings( "Tags", Reflect.List<string>( contact, "collisionTags" ).Where( t => t.Length > 0 ).Distinct().Take( 16 ).ToList() );

                if ( receiver )
                {
                    json.Value( "AllowSelf", Reflect.Get( contact, "allowSelf", true ) );
                    json.Value( "AllowOthers", Reflect.Get( contact, "allowOthers", true ) );
                    json.Value( "Type", Reflect.EnumName( contact, "receiverType", "Constant" ) );
                    json.Value( "FaceProximity", Reflect.Get( contact, "useFaceProximity", false ) );
                    json.Value( "Parameter", Reflect.Get<string>( contact, "parameter" ) ?? "" );
                    json.Value( "MinVelocity", Coords.Length( Reflect.Get( contact, "minVelocity", 0f ) ) );
                }

                json.Close();
            }

            json.Close();

            json.OpenArray( "Body" );
            foreach ( var shape in bodyShapes )
            {
                if ( model.BoneName( shape.Bone ) == null ) continue;
                json.OpenObject( null );
                json.Value( "Part", shape.Part );
                json.Value( "Shape", shape.Height > shape.Radius * 2f ? "Capsule" : "Sphere" );
                Shape( json, model, shape.Bone, shape.Radius, shape.Height, Vector3.zero, shape.Position, shape.Rotation );
                json.Close();
            }

            json.Close();
        }

        // Where a shape is at rest: its middle, the way its length goes (Unity's Y) and, for a box, the way its front faces (Z)
        private static void Shape( JsonText json, ModelData model, Transform root, float radius, float height, Vector3 size, Vector3 position, Quaternion rotation )
        {
            var scale = WorldScale( root );
            var turned = model.ToAvatarRotation * root.rotation * rotation;
            json.Value( "Bone", model.BoneName( model.NearestBone( root ) ) ?? "" );
            json.Value( "Radius", Coords.Length( radius * scale ) );
            json.Value( "Height", Coords.Length( height * scale ) );
            json.Value( "Size", V( size * Coords.Length( scale ) ) );
            json.Value( "Position", V( Coords.Position( model.ToAvatar.MultiplyPoint3x4( root.TransformPoint( position ) ) ) ) );
            json.Value( "Axis", V( Coords.Direction( turned * Vector3.up ) ) );
            json.Value( "Front", V( Coords.Direction( turned * Vector3.forward ) ) );
        }
    }
}
