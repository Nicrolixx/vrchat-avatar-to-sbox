using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRChatToSbox
{
    /// <summary>
    /// What can be said of an avatar by looking at it in the scene, before it is built: for the window's checks and its
    /// estimate of the size. Nothing is changed, and it takes a fraction of a second.
    /// </summary>
    internal sealed class AvatarFacts
    {
        // What a texture weighs once it is block compressed, its smaller copies included, and once the bundle is packed:
        // measured on a whole avatar
        private const double BytesPerPixel = 4.0 / 3.0;
        private const double PackedTextures = 0.5;
        private const double BytesPerVertex = 44.0;

        public bool HasDescriptor;
        public bool HasViewPoint;
        public bool IsHumanoid;

        /// <summary>Of what the scene shows, and of everything with what is hidden now.</summary>
        public int Triangles;
        public int AllTriangles;

        public int Vertices;
        public int Meshes;
        public int Bones;
        public int PhysBones;

        public readonly List<GameObject> MissingScripts = new List<GameObject>();
        public readonly List<GameObject> MissingMeshes = new List<GameObject>();
        public readonly List<GameObject> MissingMaterials = new List<GameObject>();
        public readonly List<Material> Materials = new List<Material>();

        /// <summary>Materials of shaders the converter knows nothing special of: colour, opacity and bumps only.</summary>
        public readonly List<Material> OtherShaders = new List<Material>();

        private readonly Dictionary<Texture, Vector2Int> textures = new Dictionary<Texture, Vector2Int>();

        public int Textures => textures.Count;

        public static AvatarFacts Read( GameObject avatar )
        {
            var facts = new AvatarFacts();
            var descriptor = Descriptor( avatar );
            facts.HasDescriptor = descriptor != null;
            facts.HasViewPoint = descriptor != null && Reflect.Get( descriptor, "ViewPosition", Vector3.zero ) != Vector3.zero;

            var animator = avatar.GetComponent<Animator>();
            facts.IsHumanoid = animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;

            var materials = new HashSet<Material>();
            var bones = new HashSet<Transform>();
            foreach ( var transform in avatar.transform.SelfAndDescendants() )
            {
                if ( IsEditorOnly( transform, avatar.transform ) ) continue;

                if ( GameObjectUtility.GetMonoBehavioursWithMissingScriptCount( transform.gameObject ) > 0 ) facts.MissingScripts.Add( transform.gameObject );
                foreach ( var component in transform.GetComponents<Component>() )
                {
                    if ( component is Renderer renderer ) facts.Read( renderer, materials, bones );
                    else if ( component != null && component.GetType().Name == "VRCPhysBone" ) facts.PhysBones++;
                }
            }

            facts.Bones = bones.Count;
            foreach ( var material in materials )
            {
                facts.Materials.Add( material );
                if ( !IsKnownShader( material ) ) facts.OtherShaders.Add( material );
                foreach ( var property in material.GetTexturePropertyNameIDs() )
                {
                    if ( material.GetTexture( property ) is Texture2D texture ) facts.textures[texture] = new Vector2Int( texture.width, texture.height );
                }
            }

            return facts;
        }

        private void Read( Renderer renderer, HashSet<Material> materials, HashSet<Transform> bones )
        {
            var skinned = renderer as SkinnedMeshRenderer;
            if ( skinned == null && !( renderer is MeshRenderer ) ) return;

            var filter = skinned == null ? renderer.GetComponent<MeshFilter>() : null;
            var mesh = skinned != null ? skinned.sharedMesh : filter != null ? filter.sharedMesh : null;
            if ( mesh == null )
            {
                // Text and other things that draw without a mesh of their own have no filter
                if ( skinned != null || filter != null ) MissingMeshes.Add( renderer.gameObject );
                return;
            }

            Meshes++;
            Vertices += mesh.vertexCount;

            var slots = renderer.sharedMaterials;
            var missing = false;
            var triangles = 0L;
            for ( var i = 0; i < mesh.subMeshCount; i++ )
            {
                if ( mesh.GetTopology( i ) == MeshTopology.Triangles ) triangles += mesh.GetIndexCount( i ) / 3;
                if ( i >= slots.Length || slots[i] == null ) missing = true;
                else materials.Add( slots[i] );
            }

            if ( missing ) MissingMaterials.Add( renderer.gameObject );
            AllTriangles += (int)triangles;
            if ( renderer.enabled && renderer.gameObject.activeInHierarchy ) Triangles += (int)triangles;

            if ( skinned != null )
            {
                foreach ( var bone in skinned.bones )
                {
                    if ( bone != null ) bones.Add( bone );
                }
            }
        }

        /// <summary>About how many bytes the avatar's bundle will have with textures of this size at most.</summary>
        public long EstimateBytes( int maxTexture )
        {
            var pixels = 0.0;
            foreach ( var size in textures.Values )
            {
                var scale = Math.Min( 1.0, maxTexture / (double)Math.Max( 1, Math.Max( size.x, size.y ) ) );
                pixels += size.x * scale * size.y * scale;
            }

            return (long)( pixels * BytesPerPixel * PackedTextures + Vertices * BytesPerVertex );
        }

        // ------------------------------------------------------------------------------------------------------------

        private static bool IsEditorOnly( Transform transform, Transform root )
        {
            for ( var t = transform; t != null && t != root; t = t.parent )
            {
                if ( t.CompareTag( "EditorOnly" ) ) return true;
            }

            return false;
        }

        private static bool IsKnownShader( Material material )
        {
            var name = material.shader != null ? material.shader.name : "";
            var original = material.GetTag( "OriginalShader", false, "" );
            if ( original.Length > 0 && name.StartsWith( "Hidden/", StringComparison.Ordinal ) ) name = original;

            return Contains( name, "poiyomi" ) || Contains( name, "liltoon" ) || Contains( name, "/lil" ) || Contains( name, "_lil/" )
                || name.StartsWith( "Standard", StringComparison.Ordinal ) || name.StartsWith( "VRChat/Mobile", StringComparison.Ordinal );
        }

        private static bool Contains( string name, string part ) => name.IndexOf( part, StringComparison.OrdinalIgnoreCase ) >= 0;

        public static Component Descriptor( GameObject avatar )
        {
            return avatar.GetComponents<Component>().FirstOrDefault( c => c != null && c.GetType().Name == "VRCAvatarDescriptor" );
        }

        /// <summary>The avatar an object is, or is a part of. Null for anything else.</summary>
        public static GameObject AvatarOf( GameObject selected )
        {
            for ( var t = selected != null ? selected.transform : null; t != null; t = t.parent )
            {
                if ( Descriptor( t.gameObject ) != null ) return t.gameObject;
            }

            return null;
        }

        /// <summary>
        /// The avatars of the open scenes: the objects with a VRC Avatar Descriptor, the ones that are shown first. In a
        /// project without the VRChat SDK, the humanoid characters.
        /// </summary>
        public static List<GameObject> FindInScenes()
        {
            var found = new List<GameObject>();
            var type = Reflect.FindType( "VRC.SDK3.Avatars.Components.VRCAvatarDescriptor" );
            for ( var i = 0; i < SceneManager.sceneCount; i++ )
            {
                var scene = SceneManager.GetSceneAt( i );
                if ( !scene.isLoaded ) continue;

                foreach ( var root in scene.GetRootGameObjects() )
                {
                    if ( type != null ) found.AddRange( root.GetComponentsInChildren( type, true ).Select( c => c.gameObject ) );
                    else found.AddRange( root.GetComponentsInChildren<Animator>( true ).Where( a => a.avatar != null && a.avatar.isHuman ).Select( a => a.gameObject ) );
                }
            }

            return found.Distinct().OrderBy( a => a.activeInHierarchy ? 0 : 1 ).ToList();
        }
    }
}
