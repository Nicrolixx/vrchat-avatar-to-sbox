using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// What may change on the avatar while it is worn: found out before the model is built, so that what is hidden now but
    /// can be shown later is exported, and what nothing ever shows or moves is not.
    /// </summary>
    internal sealed class AvatarUse
    {
        /// <summary>Objects that something switches on and off.</summary>
        public readonly HashSet<Transform> Objects = new HashSet<Transform>();

        /// <summary>Renderers that are hidden now and that something can show.</summary>
        public readonly HashSet<Renderer> Renderers = new HashSet<Renderer>();

        /// <summary>Renderers whose materials are swapped or changed: each of their slots gets a material of its own.</summary>
        public readonly HashSet<Renderer> AnimatedMaterials = new HashSet<Renderer>();

        /// <summary>Transforms that move by themselves and must be bones, whether or not a vertex follows them.</summary>
        public readonly HashSet<Transform> Bones = new HashSet<Transform>();

        /// <summary>Other transforms whose being active matters (a PhysBone, a contact, a constraint).</summary>
        public readonly HashSet<Transform> Watched = new HashSet<Transform>();

        /// <summary>Components that are switched off now and that something switches on (a PhysBone, a contact, a constraint).</summary>
        public readonly HashSet<Component> Components = new HashSet<Component>();

        /// <summary>The materials that may be swapped in, beside the ones the meshes have now.</summary>
        public readonly List<Material> ExtraMaterials = new List<Material>();

        /// <summary>The properties of a material that change at run time ("_EmissionStrength", "_Color.r").</summary>
        public readonly Dictionary<Material, HashSet<string>> MaterialProperties = new Dictionary<Material, HashSet<string>>();

        private readonly HashSet<string> shapes = new HashSet<string>( StringComparer.Ordinal );

        public static string ShapeKey( Renderer renderer, string shape ) => renderer.GetInstanceID() + "/" + shape;

        /// <summary>A blend shape whose weight changes at run time: it becomes a morph. The others are baked as they are.</summary>
        public void AddShape( Renderer renderer, string shape )
        {
            if ( renderer != null && !string.IsNullOrEmpty( shape ) ) shapes.Add( ShapeKey( renderer, shape ) );
        }

        public bool HasShape( Renderer renderer, string shape ) => shapes.Contains( ShapeKey( renderer, shape ) );

        public void AddMaterialProperty( Material material, string property )
        {
            if ( material == null ) return;
            if ( !MaterialProperties.TryGetValue( material, out var set ) ) MaterialProperties[material] = set = new HashSet<string>( StringComparer.Ordinal );
            set.Add( property );
        }

        public ISet<string> PropertiesOf( Material material )
        {
            return MaterialProperties.TryGetValue( material, out var set ) ? set : new HashSet<string>();
        }
    }

    /// <summary>
    /// The objects of the avatar whose being active matters at run time: the ones something switches, and the ones that are
    /// off now. Everything else is always there and is not listed.
    /// </summary>
    internal sealed class ObjectTable
    {
        private readonly List<Transform> items = new List<Transform>();
        private readonly Dictionary<Transform, int> index = new Dictionary<Transform, int>();
        private readonly Transform root;

        /// <param name="watched">The transforms that will ask for their object: renderers, PhysBones...</param>
        public ObjectTable( Transform root, AvatarUse use, IEnumerable<Transform> watched )
        {
            this.root = root;
            var wanted = new HashSet<Transform>( use.Objects.Where( t => t != null && t != root ) );
            foreach ( var start in watched.Concat( use.Watched ) )
            {
                for ( var t = start; t != null && t != root; t = t.parent )
                {
                    if ( !t.gameObject.activeSelf ) wanted.Add( t );
                }
            }

            // Parents first
            foreach ( var t in root.SelfAndDescendants() )
            {
                if ( !wanted.Contains( t ) ) continue;
                index[t] = items.Count;
                items.Add( t );
            }
        }

        public int Count => items.Count;

        /// <summary>The number of the listed object a transform is, or is under. -1 when it is always active.</summary>
        public int IndexOf( Transform transform )
        {
            for ( var t = transform; t != null && t != root; t = t.parent )
            {
                if ( index.TryGetValue( t, out var number ) ) return number;
            }

            return -1;
        }

        public void Write( JsonText json )
        {
            json.OpenArray( "Objects" );
            foreach ( var t in items )
            {
                json.OpenObject( null );
                json.Value( "Parent", IndexOf( t.parent ) );
                json.Value( "Active", t.gameObject.activeSelf );
                json.Close();
            }

            json.Close();
        }
    }
}
