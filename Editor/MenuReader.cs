using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>An entry of the expressions menu.</summary>
    internal sealed class MenuEntry
    {
        /// <summary>As its maker wrote it, formatting marks and all.</summary>
        public string Name = "";
        public string Type = "Button";
        public string Parameter = "";
        public float Value = 1f;
        public Texture2D Icon;
        public readonly List<string> Axes = new List<string>();
        public readonly List<string> Labels = new List<string>();
        public MenuPage Page;

        /// <summary>The page was met above: opening it goes back, its entries are listed where they were first.</summary>
        public bool GoesBack;

        /// <summary>See <see cref="MenuControl.Path"/>.</summary>
        public string Path = "";
        public string Shown = "";
        public bool IsAdult;

        /// <summary>It only continues a page that had too many entries.</summary>
        public bool IsNextPage;

        public IEnumerable<string> Parameters => ( string.IsNullOrEmpty( Parameter ) ? Enumerable.Empty<string>() : new[] { Parameter } ).Concat( Axes.Where( a => !string.IsNullOrEmpty( a ) ) );
    }

    internal sealed class MenuPage
    {
        public string Name = "";
        public readonly List<MenuEntry> Entries = new List<MenuEntry>();
    }

    /// <summary>
    /// Reads VRChat's expressions menu: of a built avatar, or of one in the scene with what VRCFury will add to it.
    /// </summary>
    internal static class MenuReader
    {
        private const int MaxDepth = 24;
        private const int MaxEntries = 4000;

        // VRCFury cuts a page with more than eight entries in two, after which the entries are not where they were put
        private static readonly Regex NextPage = new Regex( @" \(Page \d+\)$" );
        private static readonly Regex Marks = new Regex( "<[^<>]*>" );
        private static readonly Regex Spaces = new Regex( @"\s+" );

        /// <summary>The menu of an avatar whose build tools have run.</summary>
        public static MenuPage ReadBuilt( GameObject avatar )
        {
            var page = Read( MenuAsset( avatar ) );
            Locate( page );
            return page;
        }

        /// <summary>The menu an avatar will have once its build tools have run, as far as it can be told before.</summary>
        public static MenuPage ReadUnbuilt( GameObject avatar )
        {
            var page = Read( MenuAsset( avatar ) );
            try { AddFury( avatar, page ); }
            catch ( Exception e ) { Debug.LogWarning( $"[Avatar export] The menu VRCFury adds could not be read ({e.GetType().Name}: {e.Message})." ); }
            Locate( page );
            return page;
        }

        private static UnityEngine.Object MenuAsset( GameObject avatar )
        {
            var descriptor = avatar.GetComponents<Component>().FirstOrDefault( c => c != null && c.GetType().Name == "VRCAvatarDescriptor" );
            if ( descriptor == null || !Reflect.Get( descriptor, "customExpressions", true ) ) return null;
            return Reflect.Get( descriptor, "expressionsMenu" ) as UnityEngine.Object;
        }

        public static MenuPage Read( UnityEngine.Object asset )
        {
            var count = 0;
            return asset == null ? new MenuPage() : Read( asset, new Dictionary<UnityEngine.Object, MenuPage>(), ref count );
        }

        // A page that two entries open is read twice, so each can be left out alone. One that opens a page above it closes
        // a loop there
        private static MenuPage Read( UnityEngine.Object asset, Dictionary<UnityEngine.Object, MenuPage> above, ref int count )
        {
            var page = new MenuPage { Name = asset.name };
            above[asset] = page;

            if ( Reflect.Get( asset, "controls" ) is IEnumerable controls )
            {
                foreach ( var control in controls )
                {
                    if ( control == null || ++count > MaxEntries ) continue;
                    var entry = new MenuEntry
                    {
                        Name = Reflect.Get<string>( control, "name" ) ?? "",
                        Type = Reflect.EnumName( control, "type", "Button" ),
                        Parameter = Reflect.Get<string>( Reflect.Get( control, "parameter" ), "name" ) ?? "",
                        Value = Reflect.Get( control, "value", 1f ),
                        Icon = Texture( control ),
                    };

                    if ( Reflect.Get( control, "subParameters" ) is IEnumerable axes )
                    {
                        foreach ( var axis in axes ) entry.Axes.Add( Reflect.Get<string>( axis, "name" ) ?? "" );
                    }

                    if ( Reflect.Get( control, "labels" ) is IEnumerable labels )
                    {
                        foreach ( var label in labels ) entry.Labels.Add( Reflect.Get<string>( label, "name" ) ?? "" );
                    }

                    // What an entry was before it became another kind stays in the file
                    var puppet = entry.Type.EndsWith( "Puppet", StringComparison.Ordinal );
                    if ( !puppet ) { entry.Axes.Clear(); entry.Labels.Clear(); }

                    if ( entry.Type == "SubMenu" && Reflect.Get( control, "subMenu" ) is UnityEngine.Object sub && sub != null )
                    {
                        if ( above.TryGetValue( sub, out var loop ) )
                        {
                            entry.Page = loop;
                            entry.GoesBack = true;
                        }
                        else if ( above.Count < MaxDepth ) entry.Page = Read( sub, above, ref count );
                    }

                    page.Entries.Add( entry );
                }
            }

            above.Remove( asset );
            return page;
        }

        private static Texture2D Texture( object control ) => Reflect.Get( control, "icon" ) is Texture2D icon && icon != null ? icon : null;

        /// <summary>A name without its formatting marks, on one line.</summary>
        public static string Clean( string name ) => Spaces.Replace( Marks.Replace( name ?? "", "" ).Replace( "\\n", " " ), " " ).Trim();

        /// <summary>Gives every entry its path, and marks what belongs to adult content.</summary>
        private static void Locate( MenuPage root ) => Locate( root, "", false, new Dictionary<string, int>( StringComparer.Ordinal ) );

        private static void Locate( MenuPage page, string path, bool adult, Dictionary<string, int> names )
        {
            foreach ( var entry in page.Entries )
            {
                entry.Shown = Clean( entry.Name );
                if ( entry.Type == "SubMenu" && entry.Page != null && !entry.GoesBack && NextPage.IsMatch( entry.Page.Name ) )
                {
                    entry.IsNextPage = true;
                    entry.Path = path;
                    entry.IsAdult = adult;
                    Locate( entry.Page, path, adult, names );
                    continue;
                }

                var name = entry.Shown;
                if ( name.Length == 0 && entry.Icon != null ) name = entry.Icon.name;
                if ( name.Length == 0 ) name = entry.Parameters.FirstOrDefault() ?? "";
                if ( name.Length == 0 ) name = "Entry";
                if ( entry.Shown.Length == 0 ) entry.Shown = name;

                names[name] = names.TryGetValue( name, out var count ) ? count + 1 : 1;
                entry.Path = MenuControl.Join( path, count > 0 ? name + " " + ( count + 1 ) : name );
                entry.IsAdult = adult || IsAdult( entry.Name ) || entry.Parameters.Any( IsAdult );
                if ( entry.Page != null && !entry.GoesBack ) Locate( entry.Page, entry.Path, entry.IsAdult, new Dictionary<string, int>( StringComparer.Ordinal ) );
            }
        }

        private static bool IsAdult( string name )
        {
            return ContentFilter.IsAdult( name ) || ContentFilter.IsAdult( Clean( name ) ) || name.Contains( "18+" ) || name.Contains( "\U0001F51E" );
        }

        public static List<MenuControl> ToControls( MenuPage page )
        {
            var result = new List<MenuControl>();
            foreach ( var entry in page.Entries )
            {
                if ( entry.IsNextPage )
                {
                    result.AddRange( ToControls( entry.Page ) );
                    continue;
                }

                var control = new MenuControl { Path = entry.Path, Name = entry.Shown, IsSubMenu = entry.Type == "SubMenu", IsAdult = entry.IsAdult };
                if ( entry.Page != null && !entry.GoesBack ) control.Children.AddRange( ToControls( entry.Page ) );
                result.Add( control );
            }

            return result;
        }

        // VRCFury's components hold entries of their own: whole menus to merge, toggles by their path, and entries to move

        private static void AddFury( GameObject avatar, MenuPage root )
        {
            var type = Reflect.FindType( "VF.Model.VRCFury" );
            if ( type == null ) return;

            var features = new List<object>();
            foreach ( var component in avatar.GetComponentsInChildren( type, true ) )
            {
                if ( component == null || IsEditorOnly( component.transform, avatar.transform ) ) continue;
                if ( Reflect.Get( component, "content" ) is object content ) features.Add( content );
                if ( Reflect.Get( Reflect.Get( component, "config" ), "features" ) is IEnumerable older ) features.AddRange( older.Cast<object>().Where( f => f != null ) );
            }

            foreach ( var feature in features )
            {
                if ( feature.GetType().Name != "FullController" || !( Reflect.Get( feature, "menus" ) is IEnumerable menus ) ) continue;
                foreach ( var entry in menus )
                {
                    var asset = FuryAsset( Reflect.Get( entry, "menu" ) );
                    if ( asset != null ) Merge( Folder( root, Split( Reflect.Get<string>( entry, "prefix" ) ), true ), Read( asset ) );
                }
            }

            foreach ( var feature in features )
            {
                if ( feature.GetType().Name != "Toggle" ) continue;
                var name = Reflect.Get<string>( feature, "name" ) ?? "";
                var icon = Reflect.Get( feature, "enableIcon", false ) ? FuryAsset( Reflect.Get( feature, "icon" ) ) as Texture2D : null;
                if ( name.Length == 0 && icon == null ) continue;

                var path = Split( name );
                var slider = Reflect.Get( feature, "slider", false );
                var global = Reflect.Get( feature, "useGlobalParam", false ) ? Reflect.Get<string>( feature, "globalParam" ) ?? "" : "";
                var entry = new MenuEntry
                {
                    Name = path.Count > 0 ? path[path.Count - 1] : "",
                    Icon = icon,
                    Type = slider ? "RadialPuppet" : Reflect.Get( feature, "holdButton", false ) ? "Button" : "Toggle",
                    Parameter = slider ? "" : global,
                };
                if ( slider ) entry.Axes.Add( global );
                Folder( root, path.Take( Mathf.Max( 0, path.Count - 1 ) ).ToList(), true ).Entries.Add( entry );
            }

            foreach ( var feature in features )
            {
                if ( feature.GetType().Name == "MoveMenuItem" ) Move( root, Reflect.Get<string>( feature, "fromPath" ), Reflect.Get<string>( feature, "toPath" ) );
            }
        }

        private static bool IsEditorOnly( Transform transform, Transform root )
        {
            for ( var t = transform; t != null && t != root; t = t.parent ) if ( t.CompareTag( "EditorOnly" ) ) return true;
            return false;
        }

        private static UnityEngine.Object FuryAsset( object reference )
        {
            if ( Reflect.Get( reference, "objRef" ) is UnityEngine.Object asset && asset != null ) return asset;

            // Kept by its file's number when the reference was lost
            var id = Reflect.Get<string>( reference, "id" );
            if ( string.IsNullOrEmpty( id ) || id.Length < 32 ) return null;
            var path = AssetDatabase.GUIDToAssetPath( id.Substring( 0, 32 ) );
            return string.IsNullOrEmpty( path ) ? null : AssetDatabase.LoadMainAssetAtPath( path );
        }

        // A slash that belongs to a name is written with a backslash before it
        private static List<string> Split( string path )
        {
            var parts = new List<string>();
            if ( string.IsNullOrWhiteSpace( path ) ) return parts;

            var part = new StringBuilder();
            for ( var i = 0; i < path.Length; i++ )
            {
                if ( path[i] == '\\' && i + 1 < path.Length && path[i + 1] == '/' )
                {
                    part.Append( '/' );
                    i++;
                }
                else if ( path[i] == '/' )
                {
                    parts.Add( part.ToString() );
                    part.Clear();
                }
                else part.Append( path[i] );
            }

            parts.Add( part.ToString() );
            return parts;
        }

        private static List<MenuEntry> Named( MenuPage page, string name, bool folders )
        {
            var among = page.Entries.Where( e => !folders || e.Type == "SubMenu" ).ToList();
            var exact = among.Where( e => e.Name == name ).ToList();
            if ( exact.Count > 0 ) return exact;
            var clean = Clean( name );
            return clean.Length == 0 ? exact : among.Where( e => string.Equals( Clean( e.Name ), clean, StringComparison.OrdinalIgnoreCase ) ).ToList();
        }

        private static MenuPage Folder( MenuPage root, IList<string> path, bool create )
        {
            var page = root;
            foreach ( var name in path )
            {
                var folder = Named( page, name, true ).FirstOrDefault();
                if ( folder == null )
                {
                    if ( !create ) return null;
                    folder = new MenuEntry { Name = name, Type = "SubMenu" };
                    page.Entries.Add( folder );
                }

                if ( folder.Page == null ) folder.Page = new MenuPage();
                page = folder.Page;
            }

            return page;
        }

        private static void Merge( MenuPage into, MenuPage from )
        {
            var met = new Dictionary<string, int>( StringComparer.Ordinal );
            foreach ( var entry in from.Entries )
            {
                if ( entry.Type != "SubMenu" || entry.Page == null || entry.GoesBack )
                {
                    into.Entries.Add( entry );
                    continue;
                }

                // Two folders of the same name in one menu stay two
                met[entry.Name] = met.TryGetValue( entry.Name, out var count ) ? count + 1 : 1;
                var same = Named( into, entry.Name, true );
                if ( count < same.Count && same[count].Page != null && !same[count].GoesBack ) Merge( same[count].Page, entry.Page );
                else into.Entries.Add( entry );
            }
        }

        private static void Move( MenuPage root, string from, string to )
        {
            var path = Split( from );
            if ( path.Count == 0 ) return;
            var page = Folder( root, path.Take( path.Count - 1 ).ToList(), false );
            var moved = page != null ? Named( page, path[path.Count - 1], false ) : null;
            if ( moved == null || moved.Count == 0 ) return;
            page.Entries.RemoveAll( moved.Contains );

            var goal = Split( to );
            if ( goal.Count == 0 ) return;
            foreach ( var entry in moved )
            {
                if ( entry.Type == "SubMenu" && entry.Page != null )
                {
                    var parent = Folder( root, goal.Take( goal.Count - 1 ).ToList(), true );
                    if ( Named( parent, goal[goal.Count - 1], true ).Count > 0 ) Merge( Folder( root, goal, true ), entry.Page );
                    else
                    {
                        entry.Name = goal[goal.Count - 1];
                        parent.Entries.Add( entry );
                    }
                }
                else
                {
                    entry.Name = goal[goal.Count - 1];
                    Folder( root, goal.Take( goal.Count - 1 ).ToList(), true ).Entries.Add( entry );
                }
            }
        }
    }
}
