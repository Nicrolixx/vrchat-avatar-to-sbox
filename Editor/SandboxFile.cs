using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Makes of an avatar's bundle the lighter file the "VRChat Avatars" addon wears in Facepunch's own Sandbox: the avatar
    /// fitted to the body of s&amp;box's human, in its present outfit, with the toggles that fit.
    ///
    /// The work is done by a library built from SandboxBaker~, out of the code the games themselves use. It is kept as plain
    /// bytes and loaded when it is needed, so that nothing of it mixes with the project's own code.
    /// </summary>
    internal static class SandboxFile
    {
        public const string Extension = ".vrcsandbox";

        /// <summary>The addon takes no larger file from another player.</summary>
        public const int MaxMegabytes = 40;

        private const string LibraryId = "a4f0d9c27b5e4c3d8e6f1a2b3c4d5e70";

        private delegate byte[] Baker( byte[] bundle, out string[] said );

        private static Baker baker;

        /// <returns>False when it could not: the report says why.</returns>
        public static bool Write( string bundle, string file, ExportReport report )
        {
            byte[] baked;
            try
            {
                baked = Bake( File.ReadAllBytes( bundle ), out var said );
                foreach ( var line in said ) report.Warn( line );
            }
            catch ( Exception e ) when ( !( e is OutOfMemoryException ) && !( e is IOException ) )
            {
                Debug.LogException( e );
                report.Fail( "problem.sandbox", e.Message );
                return false;
            }

            if ( baked.Length > MaxMegabytes * 1048576L )
            {
                report.Fail( "problem.sandbox_large", ( baked.Length + 1048575 ) / 1048576, MaxMegabytes );
                return false;
            }

            File.WriteAllBytes( file, baked );
            report.Size = baked.Length;
            report.Info( "Prepared for the Sandbox's addon: " + ( baked.Length / 1048576f ).ToString( "0.0", System.Globalization.CultureInfo.InvariantCulture ) + " MB." );
            return true;
        }

        private static byte[] Bake( byte[] bundle, out string[] said )
        {
            if ( baker == null )
            {
                var library = AssetDatabase.LoadAssetAtPath<TextAsset>( AssetDatabase.GUIDToAssetPath( LibraryId ) );
                if ( library == null ) throw new FileNotFoundException( "SandboxBaker.dll.bytes is missing: install the exporter again." );

                var type = Assembly.Load( library.bytes ).GetType( "VRChatToSbox.Baking.SandboxBaker", true );
                baker = (Baker)Delegate.CreateDelegate( typeof( Baker ), type.GetMethod( "Bake" ) );
            }

            return baker( bundle, out said );
        }
    }
}
