using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// What is never exported: the parts of penetration systems (SPS, TPS, DPS) and what is named for sexual content. A
    /// Workshop item has to stay within Steam's rules, so there is no option to bring it in.
    /// </summary>
    internal static class ContentFilter
    {
        private static readonly HashSet<string> Words = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
        {
            "sps", "spsll", "tps", "dps", "ogb", "orifice", "orf", "penetrator", "penetration", "penetrating",
            "penis", "dick", "cock", "pussy", "vagina", "clit", "anus", "anal", "dildo", "strapon", "cum", "blowjob", "handjob", "nsfw", "lewd", "sex",
        };

        // Written without a space or a capital between their words
        private static readonly string[] Parts = { "penetrat", "bakedsps", "spsplug", "spssocket", "blowjob", "handjob", "haptics" };

        /// <summary>Whether a name, a tag or a parameter belongs to such content.</summary>
        public static bool IsAdult( string name )
        {
            if ( string.IsNullOrEmpty( name ) ) return false;
            foreach ( var part in Parts )
            {
                if ( name.IndexOf( part, StringComparison.OrdinalIgnoreCase ) >= 0 ) return true;
            }

            return Split( name ).Any( Words.Contains );
        }

        /// <summary>Whether an object, or one it is under, is named so.</summary>
        public static bool IsAdult( Transform transform, Transform root )
        {
            for ( var t = transform; t != null && t != root; t = t.parent )
            {
                if ( IsAdult( t.name ) ) return true;
            }

            return false;
        }

        // "TPS_Pen_Root", "BakedSpsPlug" and "Tail 2" to their words
        private static IEnumerable<string> Split( string name )
        {
            var start = 0;
            for ( var i = 1; i <= name.Length; i++ )
            {
                var end = i == name.Length || char.IsLetter( name[i] ) != char.IsLetter( name[i - 1] ) || ( char.IsUpper( name[i] ) && char.IsLower( name[i - 1] ) );
                if ( !end ) continue;
                if ( char.IsLetter( name[start] ) ) yield return name.Substring( start, i - start );
                start = i;
            }
        }
    }
}
