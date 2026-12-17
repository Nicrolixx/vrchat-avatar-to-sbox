using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Turns a Unity material into a VRC Toon material: Poiyomi Toon (its 10.0 property set, with the 9.x differences
    /// handled) and lilToon part by part, and any other shader as Unity's Standard one. The work is
    /// <see cref="MaterialConversion"/>'s; this is the way in.
    /// </summary>
    internal static class MaterialConverter
    {
        /// <summary>A shader parameter that follows an animated material property.</summary>
        internal struct AnimatedParameter
        {
            /// <summary>The parameter's name in a bundle.</summary>
            public string Key;

            /// <summary>Which number of a vector, 0 to 3, or -1 for the whole value.</summary>
            public int Component;

            public float Scale;
            public float Offset;
        }

        /// <summary>
        /// What a material property of Unity changes in the converted material, when an animation changes it. A vector's or a
        /// colour's number is asked for by its name ("_Color.r"). Nothing when it has no effect on the conversion.
        /// </summary>
        public static IList<AnimatedParameter> MapAnimated( Material material, string property )
        {
            if ( material == null || string.IsNullOrEmpty( property ) ) return NoParameters;

            if ( lastLinks == null || lastMaterial != material || EditorApplication.timeSinceStartup - lastTime > 5.0 )
            {
                // Converted without its images: what the conversion writes down is what each property does, and nothing of it
                // can differ from how the exported material is made
                lastProps = new MaterialProps( material );
                var conversion = new MaterialConversion( lastProps, null, new Vmat(), null, null );
                conversion.Run();
                lastLinks = conversion.Links;
                lastMaterial = material;
                lastTime = EditorApplication.timeSinceStartup;
            }

            MaterialConversion.SplitChannel( property, out var name, out var channel );
            return lastLinks.TryGetValue( lastProps.Original( name ) + channel, out var found ) ? (IList<AnimatedParameter>)found : NoParameters;
        }

        private static readonly AnimatedParameter[] NoParameters = new AnimatedParameter[0];

        // Animations ask for one property after another of the same material
        private static Dictionary<string, List<AnimatedParameter>> lastLinks;
        private static Material lastMaterial;
        private static MaterialProps lastProps;
        private static double lastTime;

        public static bool IsPoiyomi( MaterialProps props )
        {
            return props.ShaderName.IndexOf( "poiyomi", StringComparison.OrdinalIgnoreCase ) >= 0;
        }

        public static bool IsLilToon( MaterialProps props )
        {
            return props.ShaderName.IndexOf( "liltoon", StringComparison.OrdinalIgnoreCase ) >= 0
                || props.ShaderName.StartsWith( "Hidden/lil", StringComparison.OrdinalIgnoreCase )
                || props.ShaderName.StartsWith( "_lil/", StringComparison.OrdinalIgnoreCase );
        }

        /// <param name="morphs">Whether a mesh that uses the material has blend shapes.</param>
        /// <param name="animated">The properties that change at run time, or null: what they belong to is exported even if it is off now.</param>
        public static Vmat Convert( Material material, TextureExporter textures, bool morphs, ISet<string> animated, ExportReport report )
        {
            var vmat = new Vmat { Plain = textures.Plain };
            vmat.Feature( "F_MORPH_SUPPORTED", morphs );
            new MaterialConversion( new MaterialProps( material ), textures, vmat, animated, report ).Run();
            return vmat;
        }
    }
}
