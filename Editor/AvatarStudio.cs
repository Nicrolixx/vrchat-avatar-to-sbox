using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// The avatar as a statue in a scene of its own, to be photographed as often as one likes: the meshes it draws, baked
    /// with the arms lowered. The avatar it was made from is only read, and can go once the statue stands.
    /// </summary>
    internal sealed class AvatarStudio : IDisposable
    {
        private const float FieldOfView = 20f;
        private const float ArmsFromVertical = 28f;
        private static readonly Color Background = new Color32( 46, 50, 58, 255 );

        private readonly List<Mesh> baked = new List<Mesh>();
        private PreviewRenderUtility preview;
        private GameObject statue;
        private Bounds bounds;

        /// <summary>Null when the avatar draws nothing. When it fails, nothing stays behind.</summary>
        public static AvatarStudio Open( GameObject avatar )
        {
            var studio = new AvatarStudio();
            try
            {
                studio.preview = new PreviewRenderUtility();
                studio.Build( avatar );
                if ( studio.Measure() ) return studio;
            }
            catch
            {
                studio.Dispose();
                throw;
            }

            studio.Dispose();
            return null;
        }

        public void Dispose()
        {
            preview?.Cleanup();
            preview = null;
            if ( statue != null ) UnityEngine.Object.DestroyImmediate( statue );
            foreach ( var mesh in baked )
            {
                if ( mesh != null ) UnityEngine.Object.DestroyImmediate( mesh );
            }

            baked.Clear();
        }

        public byte[] Png( PictureView view )
        {
            var picture = Draw( view, AvatarPicture.Size );
            if ( picture == null ) return null;
            try
            {
                return picture.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate( picture );
            }
        }

        /// <summary>The picture as a texture, which the caller destroys.</summary>
        public Texture2D Draw( PictureView view, int size )
        {
            var up = Vector3.up;
            var toCamera = ( Quaternion.AngleAxis( view?.Angle ?? PictureView.UsualAngle, up ) * Vector3.forward + up * 0.08f ).normalized;
            var rotation = Quaternion.LookRotation( -toCamera, up );

            var shown = bounds;
            if ( view != null && view.Bust )
            {
                // The upper part, around the middle of the body and not of what it holds out
                var height = bounds.size.y * 0.34f;
                shown = new Bounds( new Vector3( 0f, bounds.max.y - height * 0.5f, 0f ), new Vector3( height * 0.6f, height, height * 0.6f ) );
            }

            Extents( shown, rotation, out var halfWidth, out var halfHeight, out var halfDepth );
            Extents( bounds, rotation, out _, out _, out var wholeDepth );

            var distance = Mathf.Max( halfWidth, halfHeight ) * 1.03f / Mathf.Tan( FieldOfView * 0.5f * Mathf.Deg2Rad ) + halfDepth;
            var camera = preview.camera;
            camera.transform.SetPositionAndRotation( shown.center + toCamera * distance, rotation );
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = Mathf.Max( 0.01f, distance - wholeDepth * 2f - 0.5f );
            camera.farClipPlane = distance + wholeDepth * 2f + 0.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;

            // One light from above the camera's shoulder, a weak one from the other side
            preview.lights[0].intensity = 1.1f;
            preview.lights[0].transform.rotation = Quaternion.LookRotation( -( toCamera + up * 0.6f + rotation * Vector3.right * 0.5f ).normalized, up );
            preview.lights[1].intensity = 0.35f;
            preview.lights[1].transform.rotation = Quaternion.LookRotation( -( toCamera - rotation * Vector3.right * 1.2f ).normalized, up );
            preview.ambientColor = new Color( 0.42f, 0.42f, 0.44f );

            preview.BeginStaticPreview( new Rect( 0, 0, size, size ) );
            preview.Render( false, false );
            return preview.EndStaticPreview();
        }

        // ------------------------------------------------------------------------------------------------------------

        // Copies of the avatar's transforms and renderers only: none of the scripts on the avatar runs here
        private void Build( GameObject avatar )
        {
            var skeleton = New( "Avatar picture" );
            try
            {
                preview.AddSingleGO( skeleton );
                var copies = new Dictionary<Transform, Transform>();
                Copy( avatar.transform, skeleton.transform, copies );
                skeleton.transform.localScale = avatar.transform.lossyScale;
                LowerArms( avatar, copies );

                statue = New( "Avatar picture" );
                preview.AddSingleGO( statue );
                foreach ( var renderer in avatar.GetComponentsInChildren<Renderer>( true ) )
                {
                    if ( renderer.enabled && IsShown( renderer.transform, avatar.transform ) ) Add( renderer, copies );
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate( skeleton );
            }
        }

        private static GameObject New( string name ) => EditorUtility.CreateGameObjectWithHideFlags( name, HideFlags.HideAndDontSave );

        // The avatar itself may be switched off in the scene
        private static bool IsShown( Transform transform, Transform root )
        {
            for ( var t = transform; t != null && t != root; t = t.parent )
            {
                if ( !t.gameObject.activeSelf || t.CompareTag( "EditorOnly" ) ) return false;
            }

            return true;
        }

        private static void Copy( Transform source, Transform target, Dictionary<Transform, Transform> copies )
        {
            copies[source] = target;
            foreach ( Transform child in source )
            {
                var copy = New( child.name ).transform;
                copy.SetParent( target, false );
                copy.localPosition = child.localPosition;
                copy.localRotation = child.localRotation;
                copy.localScale = child.localScale;
                Copy( child, copy, copies );
            }
        }

        // A renderer as a plain mesh, where it stands now
        private void Add( Renderer renderer, Dictionary<Transform, Transform> copies )
        {
            var place = copies[renderer.transform];
            Mesh mesh;
            var scale = Vector3.one;

            if ( renderer is SkinnedMeshRenderer skinned )
            {
                if ( skinned.sharedMesh == null ) return;

                var copy = place.gameObject.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = skinned.sharedMesh;
                copy.bones = Array.ConvertAll( skinned.bones, b => b != null && copies.TryGetValue( b, out var bone ) ? bone : b );
                copy.rootBone = skinned.rootBone != null && copies.TryGetValue( skinned.rootBone, out var root ) ? root : null;
                for ( var i = 0; i < skinned.sharedMesh.blendShapeCount; i++ ) copy.SetBlendShapeWeight( i, skinned.GetBlendShapeWeight( i ) );

                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                baked.Add( mesh );
                copy.BakeMesh( mesh, true );
                if ( mesh.vertexCount == 0 ) return;
            }
            else if ( renderer is MeshRenderer )
            {
                var filter = renderer.GetComponent<MeshFilter>();
                mesh = filter != null ? filter.sharedMesh : null;
                if ( mesh == null ) return;
                scale = place.lossyScale;
            }
            else return;

            var part = New( renderer.name );
            part.transform.SetParent( statue.transform, false );
            part.transform.SetPositionAndRotation( place.position, place.rotation );

            // A baked mesh carries its renderer's scale; a plain one keeps its own
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
        }

        // Avatars are made with the arms straight out, which is wide and says little of how it looks when worn
        private static void LowerArms( GameObject avatar, Dictionary<Transform, Transform> copies )
        {
            var animator = avatar.GetComponent<Animator>();
            if ( animator == null || animator.avatar == null || !animator.avatar.isHuman ) return;

            // An Animator outside a playing scene answers no bone: they are found by the names the avatar maps. Clothes
            // can bring bones of the same name: the body's is the one that carries the most below it.
            var bones = new Dictionary<string, KeyValuePair<Transform, int>>();
            foreach ( var copy in copies.Values )
            {
                var carried = copy.GetComponentsInChildren<Transform>( true ).Length;
                if ( !bones.TryGetValue( copy.name, out var known ) || carried > known.Value ) bones[copy.name] = new KeyValuePair<Transform, int>( copy, carried );
            }

            var human = animator.avatar.humanDescription.human;
            Transform Bone( string name )
            {
                foreach ( var bone in human )
                {
                    if ( bone.humanName == name ) return bones.TryGetValue( bone.boneName, out var found ) ? found.Key : null;
                }

                return null;
            }

            Lower( Bone( "LeftUpperArm" ), Bone( "LeftLowerArm" ) );
            Lower( Bone( "RightUpperArm" ), Bone( "RightLowerArm" ) );
        }

        private static void Lower( Transform upper, Transform lower )
        {
            if ( upper == null || lower == null ) return;

            var direction = lower.position - upper.position;
            if ( direction.sqrMagnitude < 1e-8f ) return;

            var angle = Vector3.Angle( direction, Vector3.down );
            if ( angle <= ArmsFromVertical ) return;

            var target = Vector3.RotateTowards( direction, Vector3.down, ( angle - ArmsFromVertical ) * Mathf.Deg2Rad, 0f );
            upper.rotation = Quaternion.FromToRotation( direction, target ) * upper.rotation;
        }

        private bool Measure()
        {
            var found = false;
            foreach ( var renderer in statue.GetComponentsInChildren<MeshRenderer>() )
            {
                if ( found ) bounds.Encapsulate( renderer.bounds );
                else bounds = renderer.bounds;

                found = true;
            }

            return found && bounds.size.sqrMagnitude > 1e-8f;
        }

        // Half of what the box covers across, up and along a camera turned like this
        private static void Extents( Bounds bounds, Quaternion rotation, out float halfWidth, out float halfHeight, out float halfDepth )
        {
            var right = rotation * Vector3.right;
            var up = rotation * Vector3.up;
            var forward = rotation * Vector3.forward;
            var extents = bounds.extents;

            halfWidth = Mathf.Abs( right.x ) * extents.x + Mathf.Abs( right.y ) * extents.y + Mathf.Abs( right.z ) * extents.z;
            halfHeight = Mathf.Abs( up.x ) * extents.x + Mathf.Abs( up.y ) * extents.y + Mathf.Abs( up.z ) * extents.z;
            halfDepth = Mathf.Abs( forward.x ) * extents.x + Mathf.Abs( forward.y ) * extents.y + Mathf.Abs( forward.z ) * extents.z;
        }
    }
}
