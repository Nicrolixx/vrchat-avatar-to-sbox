using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VRChatToSbox
{
    /// <summary>
    /// An export's report in the words of someone who makes avatars and not shaders, for the window's result page.
    /// </summary>
    internal static class ReportText
    {
        private static readonly Regex AboutMaterial = new Regex( "^Material '(.+?)': (.+)$", RegexOptions.Singleline );
        private static readonly Regex FeatureList = new Regex( "^(not converted|close but not the same): (.+?)\\.?$", RegexOptions.Singleline );
        private static readonly Regex OtherShader = new Regex( "^its shader '(.+)', read as" );

        /// <summary>
        /// A material's name as its author gave it. VRCFury names its copies "VRCFury (material) _ (object)".
        /// </summary>
        public static string MaterialName( string name )
        {
            name = ( name ?? "" ).Replace( "(Instance)", "" ).Replace( "(Clone)", "" ).Trim();
            if ( !name.StartsWith( "VRCFury ", StringComparison.Ordinal ) ) return name;

            name = name.Substring( 8 );
            var cut = name.IndexOf( " _ ", StringComparison.Ordinal );
            return cut > 0 ? name.Substring( 0, cut ) : name;
        }

        /// <summary>What the materials lost on the way: each material once, with what is not as in VRChat.</summary>
        public static List<KeyValuePair<string, List<string>>> Approximations( ExportReport report )
        {
            var materials = new SortedDictionary<string, List<string>>( StringComparer.CurrentCultureIgnoreCase );
            foreach ( var line in report.Warnings.Concat( report.Infos ) )
            {
                var match = AboutMaterial.Match( line );
                if ( !match.Success ) continue;

                var name = MaterialName( match.Groups[1].Value );
                if ( !materials.TryGetValue( name, out var said ) ) materials[name] = said = new List<string>();
                var what = Plain( match.Groups[2].Value );
                if ( !said.Contains( what ) ) said.Add( what );
            }

            return materials.ToList();
        }

        private static string Plain( string text )
        {
            var list = FeatureList.Match( text );
            if ( !list.Success ) return Sentence( text );

            var phrases = MaterialTexts.Split( list.Groups[2].Value ).Select( Phrase ).Distinct();
            return Texts.Get( list.Groups[1].Value == "not converted" ? "lost.out" : "lost.close", string.Join( "; ", phrases ) );
        }

        private static string Phrase( string phrase )
        {
            var shader = OtherShader.Match( phrase );
            return shader.Success ? Texts.Get( "lost.shader", shader.Groups[1].Value ) : MaterialTexts.Get( phrase );
        }

        private static string Sentence( string text )
        {
            text = text.Trim().TrimEnd( '.' );
            return text.Length == 0 ? text : char.ToUpperInvariant( text[0] ) + text.Substring( 1 );
        }

        /// <summary>The warnings that are not about a material.</summary>
        public static List<string> OtherWarnings( ExportReport report )
        {
            return report.Warnings.Where( w => !AboutMaterial.IsMatch( w ) ).ToList();
        }

        /// <summary>Why the export failed, in the person's language where there are words for it.</summary>
        public static List<string> Problems( ExportReport report )
        {
            var known = report.Problems.Select( p => Texts.In( Texts.English, p.Key, p.Value ) ).ToList();
            return report.Problems.Select( p => Texts.Get( p.Key, p.Value ) ).Concat( report.Errors.Where( e => !known.Contains( e ) ) ).ToList();
        }

        /// <summary>The whole report as text, for a file or to send to someone who helps. In English.</summary>
        public static string Full( ExportReport report )
        {
            var text = new StringBuilder();
            text.AppendLine( report.Success ? "SUCCESS" : "FAILED" );
            text.AppendLine( "Output: " + report.OutputFolder );
            foreach ( var line in report.Errors ) text.AppendLine( "ERROR " + line );
            foreach ( var line in report.Warnings ) text.AppendLine( "WARN  " + line );
            foreach ( var line in report.Infos ) text.AppendLine( "INFO  " + line );
            return text.ToString();
        }
    }
}
