using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Where something holds a bone against its parent, from Unity's numbers to the exported skeleton's.
    ///
    /// The skeleton is written at unit scale: the scales the avatar has are baked into where the bones are, so a local
    /// position takes the parent's scale along, and a scale is told against the one the bone was exported with.
    /// </summary>
    internal static class BoneSpace
    {
        private static bool IsRoot( ModelData model, Transform bone )
        {
            return !model.BoneIndex.TryGetValue( bone, out var index ) || model.Bones[index].Parent < 0;
        }

        /// <summary>A local position of the bone (Transform.localPosition), in the parent bone's space in the game.</summary>
        public static Vector3 Position( ModelData model, Transform bone, Vector3 localPosition )
        {
            var scaled = bone.parent != null ? Vector3.Scale( localPosition, bone.parent.lossyScale ) : localPosition;
            return IsRoot( model, bone ) ? Coords.Position( scaled ) : Coords.FilePosition( scaled );
        }

        /// <summary>A local rotation of the bone (Transform.localRotation), in the parent bone's space in the game.</summary>
        public static Quaternion Rotation( ModelData model, Transform bone, Quaternion localRotation )
        {
            return IsRoot( model, bone ) ? Coords.ModelRotation( localRotation ) : Coords.FileRotation( localRotation );
        }

        /// <summary>A local scale of the bone (Transform.localScale): 1 is the size it was exported at.</summary>
        public static Vector3 Scale( Transform bone, Vector3 localScale )
        {
            var exported = bone.localScale;
            return Swap( new Vector3( Ratio( localScale.x, exported.x ), Ratio( localScale.y, exported.y ), Ratio( localScale.z, exported.z ) ) );
        }

        /// <summary>A bone's own axes are Unity's x, z and y in the game.</summary>
        private static Vector3 Swap( Vector3 v ) => new Vector3( v.x, v.z, v.y );

        private static float Ratio( float value, float exported ) => Mathf.Abs( exported ) > 1e-6f ? value / exported : 1f;

        /// <summary>A length vector in Unity's axes, in the game's units.</summary>
        public static Vector3 Units( Vector3 metres ) => metres * Coords.MetersToUnits;
    }
}
