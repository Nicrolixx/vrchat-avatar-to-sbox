using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRChatToSbox
{
    // The page one exports from
    public sealed partial class ExportWindow
    {
        private static readonly int[] PresetSizes = { 1024, 2048, 4096 };
        private static readonly string[] PresetKeys = { "quality.light", "quality.standard", "quality.high" };

        private PictureBox picture;
        private VisualElement avatarList;
        private VisualElement pictureTools;
        private Label avatarNumbers;
        private VisualElement checkList;
        private VisualElement quality;
        private Foldout toggles;
        private VisualElement toggleRows;
        private VisualElement place;
        private Label status;
        private Button exportButton;
        private string shownChecks;
        private string shownPlace;

        private void ForgetMain()
        {
            picture = null;
            avatarList = pictureTools = checkList = quality = toggleRows = place = null;
            toggles = null;
            avatarNumbers = status = null;
            exportButton = null;
            largestTexture = null;
            shownChecks = shownPlace = null;
        }

        private void DrawMain( VisualElement root )
        {
            var scroll = new ScrollView( ScrollViewMode.Vertical );
            scroll.AddToClassList( "page" );
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            checkList = Ui.Box( "checks" );
            place = Ui.Box( "place" );

            scroll.Add( AvatarCard() );
            scroll.Add( checkList );
            scroll.Add( ContentCard() );
            scroll.Add( Ui.Card( "3", Texts.Get( "step.place" ), place ) );
            scroll.Add( AdvancedFold() );
            root.Add( scroll );

            status = Ui.Text( "", "status" );
            exportButton = Ui.Button( "", () => EditorApplication.delayCall += Export, "button primary big" );
            root.Add( Ui.Box( "footer", status, exportButton ) );

            RefreshAvatar();
            RefreshState();
            factsOld |= facts == null;
        }

        // ------------------------------------------------------------------------------------------------------------
        // 1. The avatar

        private VisualElement AvatarCard()
        {
            picture = new PictureBox { tooltip = Texts.Get( "picture.hint" ), Turned = Remember };
            pictureTools = Ui.Box( "picture-tools" );
            avatarList = Ui.Box( "avatar-list" );
            avatarNumbers = Ui.Text( "", "text dim" );

            var card = Ui.Card( "1", Texts.Get( "step.avatar" ),
                Ui.Box( "avatar",
                    Ui.Box( "avatar-left", picture, pictureTools ),
                    Ui.Box( "avatar-right", avatarList, avatarNumbers ) ) );

            // Dropped anywhere on the card, not only on the field
            card.RegisterCallback<DragUpdatedEvent>( e =>
            {
                if ( !( DragAndDrop.objectReferences.FirstOrDefault() is GameObject ) ) return;
                DragAndDrop.visualMode = DragAndDropVisualMode.Link;
                e.StopPropagation();
            } );
            card.RegisterCallback<DragPerformEvent>( e =>
            {
                if ( !( DragAndDrop.objectReferences.FirstOrDefault() is GameObject dropped ) ) return;
                DragAndDrop.AcceptDrag();
                e.StopPropagation();
                EditorApplication.delayCall += () => Pick( dropped );
            } );
            return card;
        }

        // A part of an avatar stands for the avatar
        private void Pick( GameObject thing )
        {
            if ( thing == null ) return;
            var whole = AvatarFacts.AvatarOf( thing );
            SetAvatar( whole != null ? whole : thing );
        }

        private void RefreshAvatar()
        {
            if ( avatarList == null ) return;

            avatarList.Clear();
            var field = new ObjectField { objectType = typeof( GameObject ), allowSceneObjects = true, value = avatar, tooltip = Texts.Get( "avatar.field" ) };
            field.AddToClassList( "avatar-field" );
            field.RegisterValueChangedCallback( e => SetAvatar( e.newValue as GameObject ) );
            avatarList.Add( field );

            if ( found.Count > 1 )
            {
                var names = found.Select( a => a == null ? "" : a.activeInHierarchy ? a.name : Texts.Get( "avatar.hidden", a.name ) ).ToList();
                var index = found.IndexOf( avatar );
                var others = Ui.Text( Texts.Get( "avatar.several", found.Count ), "text dim" );
                avatarList.Add( others );
                if ( index < 0 ) names.Insert( 0, Texts.Get( "avatar.pick" ) );
                avatarList.Add( Ui.Choice( null, null, names, Mathf.Max( index, 0 ), i => Pick( found[index < 0 ? Mathf.Max( i - 1, 0 ) : i] ) ) );
            }

            avatarList.Add( Ui.Button( Texts.Get( "avatar.use_selection" ), () => Pick( Selection.activeGameObject ), "link left" ) );
            avatarNumbers.text = facts == null ? "" : Texts.Get( "avatar.numbers",
                Texts.Number( facts.Triangles ), Texts.Number( facts.Materials.Count ), Texts.Number( facts.Textures ), Texts.Number( facts.PhysBones ) );

            picture.Show( studio, choices.Picture, Texts.Get( avatar == null ? "picture.no_avatar" : "picture.none" ) );
            RefreshPictureTools();
            RefreshQuality();
            RefreshToggles();
        }

        private void RefreshPictureTools()
        {
            pictureTools.Clear();
            if ( avatar == null ) return;

            if ( !string.IsNullOrEmpty( choices.Picture.File ) )
            {
                pictureTools.Add( Ui.Button( Texts.Get( "picture.avatar" ), () => SetPictureFile( null ), "link" ) );
                return;
            }

            pictureTools.Add( Framing( choices.Picture, () =>
            {
                Remember();
                picture.Redraw();
                RefreshPictureTools();
            } ) );
            pictureTools.Add( Ui.Button( Texts.Get( "picture.file" ), () =>
            {
                var chosen = AskForImage();
                if ( chosen != null ) SetPictureFile( chosen );
            }, "link" ) );
        }

        // The whole body, or the head and shoulders
        private static VisualElement Framing( PictureView view, Action changed )
        {
            return Ui.Segments( new[] { Texts.Get( "picture.whole" ), Texts.Get( "picture.bust" ) }, view.Bust ? 1 : 0, i =>
            {
                view.Bust = i == 1;
                changed();
            } );
        }

        private static string AskForImage()
        {
            var path = EditorUtility.OpenFilePanelWithFilters( Texts.Get( "picture.file" ), "", new[] { Texts.Get( "picture.images" ), "png,jpg,jpeg" } );
            if ( string.IsNullOrEmpty( path ) ) return null;
            if ( AvatarPicture.FromFile( path ) != null ) return path;

            EditorUtility.DisplayDialog( "VRChat to s&box", Texts.Get( "picture.unreadable" ), "OK" );
            return null;
        }

        private void SetPictureFile( string path )
        {
            choices.Picture.File = path;
            Remember();
            picture.Redraw();
            RefreshPictureTools();
        }

        // ------------------------------------------------------------------------------------------------------------
        // 2. What is exported

        private VisualElement ContentCard()
        {
            quality = Ui.Box( "quality" );
            toggleRows = Ui.Box( "toggles" );
            toggles = Ui.Fold( "", "toggles", toggleRows );
            return Ui.Card( "2", Texts.Get( "step.content" ), Ui.Text( Texts.Get( "quality" ) ), quality, toggles );
        }

        private void RefreshQuality()
        {
            if ( quality == null ) return;

            quality.Clear();
            for ( var i = 0; i < PresetSizes.Length; i++ )
            {
                var size = PresetSizes[i];
                var button = Ui.Button( "", () => SetTextureSize( size ), choices.MaxTextureSize == size ? "preset picked" : "preset" );
                button.tooltip = Texts.Get( PresetKeys[i] + ".hint", size );
                button.Add( Ui.Text( Texts.Get( PresetKeys[i] ), "preset-name" ) );
                button.Add( Ui.Text( destination == Destination.Project || facts == null
                    ? Texts.Get( "quality.pixels", size )
                    : Texts.Get( "quality.about", Texts.Size( choices.Estimate( facts, size ) ) ), "preset-size" ) );
                quality.Add( button );
            }
        }

        private void SetTextureSize( int size )
        {
            choices.MaxTextureSize = size;
            Remember();
            RefreshQuality();
            RefreshState();
            largestTexture?.SetValueWithoutNotify( size.ToString() );
        }

        private void RefreshToggles()
        {
            if ( toggles == null ) return;

            var listed = avatar != null && facts != null && destination != Destination.Project && choices.ExportToggles;
            toggles.style.display = listed ? DisplayStyle.Flex : DisplayStyle.None;
            toggleRows.Clear();
            if ( !listed ) return;

            var controls = AnimatorExporter.ListControls( avatar );
            toggleRows.Add( Ui.Text( Texts.Get( controls.Count == 0 ? "toggles.none" : "toggles.hint" ), "text dim" ) );
            foreach ( var control in controls ) AddControl( toggleRows, control, true );
            CountToggles( controls );
        }

        private bool Keeps( MenuControl control ) => !control.IsAdult && !choices.Excluded.Contains( control.Path );

        private void AddControl( VisualElement under, MenuControl control, bool parentKept )
        {
            var kept = parentKept && Keeps( control );
            var check = Ui.Check( control.Name, control.IsAdult ? Texts.Get( "toggles.adult.why" ) : null, kept, value =>
            {
                choices.Excluded.Remove( control.Path );
                if ( !value ) choices.Excluded.Add( control.Path );
                Remember();

                // What is under it follows, once the change is told to everyone
                EditorApplication.delayCall += RefreshToggles;
            } );
            check.SetEnabled( parentKept && !control.IsAdult );
            check.AddToClassList( "toggle" );

            var row = Ui.Box( "toggle-row" );
            under.Add( row );
            var arrow = Ui.Button( "", null, "arrow" );
            row.Add( arrow );
            row.Add( check );
            if ( control.IsAdult ) row.Add( Ui.Text( Texts.Get( "toggles.adult" ), "tag" ) );

            // What is in an adult menu is left out with it, and is not spelled out
            if ( control.Children.Count == 0 || control.IsAdult )
            {
                arrow.style.visibility = Visibility.Hidden;
                return;
            }

            var state = "VRChatToSbox.Menu." + control.Path;
            var children = Ui.Box( "toggle-children" );
            void Show( bool open )
            {
                children.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                arrow.text = open ? "▾" : "▸";
            }

            Show( SessionState.GetBool( state, false ) );
            arrow.clicked += () =>
            {
                var open = !SessionState.GetBool( state, false );
                SessionState.SetBool( state, open );
                Show( open );
            };

            under.Add( children );
            foreach ( var child in control.Children ) AddControl( children, child, kept );
        }

        private void CountToggles( List<MenuControl> controls )
        {
            var all = 0;
            var kept = 0;
            void Count( List<MenuControl> list, bool parentKept )
            {
                foreach ( var control in list )
                {
                    var keeps = parentKept && Keeps( control );
                    if ( !control.IsSubMenu )
                    {
                        all++;
                        if ( keeps ) kept++;
                    }

                    Count( control.Children, keeps );
                }
            }

            Count( controls, true );
            toggles.text = all == 0 ? Texts.Get( "toggles" ) : Texts.Get( "toggles.count", kept, all );
        }

        // ------------------------------------------------------------------------------------------------------------
        // 3. Where it goes

        private void RefreshPlace()
        {
            var game = PickedGame;
            var showing = destination + "|" + game?.ImportFolder + "|" + games?.Count + "|" + project + "|" + serverDrawn;
            if ( place == null || shownPlace == showing ) return;

            shownPlace = showing;
            place.Clear();
            switch ( destination )
            {
                case Destination.Game: DrawGame( place ); break;
                case Destination.Project: DrawProject( place ); break;
                case Destination.Server: DrawServer( place ); break;
            }

            if ( destination != Destination.Game ) place.Add( Ui.Button( Texts.Get( "place.to_game" ), () => SetDestination( Destination.Game ), "link left" ) );
        }

        private List<SboxGame> Games()
        {
            if ( games != null ) return games;
            games = GameFolder.Find();

            // One that was picked by hand, outside of Steam's libraries
            if ( GameFolder.Read( gameFolder ) is SboxGame other && games.All( g => !SameFolder( g, other ) ) ) games.Add( other );
            return games;
        }

        private static bool SameFolder( SboxGame a, SboxGame b ) => string.Equals( a.ImportFolder, b.ImportFolder, StringComparison.OrdinalIgnoreCase );

        private SboxGame PickedGame => Games().FirstOrDefault( g => g.ImportFolder == gameFolder ) ?? Games().FirstOrDefault();

        private void DrawGame( VisualElement into )
        {
            var game = PickedGame;
            if ( game == null )
            {
                into.Add( Ui.Text( Texts.Get( "game.none" ) ) );
            }
            else
            {
                if ( games.Count > 1 ) into.Add( Ui.Choice( null, null, games.Select( g => g.Title ).ToList(), games.IndexOf( game ), i => PickGame( games[i] ) ) );
                else into.Add( Ui.Text( game.Title, "text strong" ) );
                into.Add( Ui.Text( Texts.Get( game.IsSandbox ? "game.sandbox.what" : "game.what" ), "text dim" ) );
                if ( game.IsSandbox ) into.Add( Ui.Text( Texts.Get( "game.sandbox.clear" ), "text dim" ) );
            }

            into.Add( Ui.Box( "links",
                Ui.Button( Texts.Get( "game.look_again" ), () =>
                {
                    games = null;
                    shownPlace = null;
                    RefreshState();
                }, "link left" ),
                Ui.Button( Texts.Get( "game.choose" ), BrowseGame, "link left" ) ) );
        }

        private void BrowseGame()
        {
            var chosen = EditorUtility.OpenFolderPanel( Texts.Get( "game.choose.title" ), "", "" );
            if ( string.IsNullOrEmpty( chosen ) ) return;

            var game = GameFolder.Read( chosen );
            if ( game != null ) PickGame( game );
            else EditorUtility.DisplayDialog( "VRChat to s&box", Texts.Get( "game.not_there" ), "OK" );
        }

        private void PickGame( SboxGame game )
        {
            gameFolder = game.ImportFolder;
            EditorPrefs.SetString( GamePref, gameFolder );
            games = null;
            shownPlace = null;
            RefreshState();
        }

        // ------------------------------------------------------------------------------------------------------------
        // Ready or not

        private void RefreshState()
        {
            if ( checkList == null ) return;

            RefreshPlace();
            var checks = AvatarChecks.Run( Now() );
            var blocking = checks.Count( c => c.Level == CheckLevel.Blocking );
            var warnings = checks.Count( c => c.Level == CheckLevel.Warning );

            exportButton.text = destination == Destination.Game ? Texts.Get( "export.game" )
                : Texts.Get( destination == Destination.Server ? "export.server" : "export.project" );
            exportButton.SetEnabled( blocking == 0 && avatar != null );

            status.text = blocking > 0 ? Texts.Get( blocking == 1 ? "status.blocked" : "status.blocked_several", blocking )
                : warnings > 0 ? Texts.Get( warnings == 1 ? "status.warning" : "status.warnings", warnings )
                : Texts.Get( "status.ready" );
            status.EnableInClassList( "bad", blocking > 0 );
            status.EnableInClassList( "good", blocking == 0 );

            // Drawn again only when something is different: a button must not go away under the mouse
            var showing = string.Join( "|", checks.Select( c => c.Id + ":" + string.Join( ",", c.Values ) ) );
            if ( showing == shownChecks ) return;
            shownChecks = showing;

            checkList.Clear();
            foreach ( var check in checks ) checkList.Add( CheckRow( check ) );
        }

        private static VisualElement CheckRow( Check check )
        {
            var level = check.Level == CheckLevel.Blocking ? "bad" : check.Level == CheckLevel.Warning ? "warn" : "note";
            var row = Ui.Box( "check-row " + level,
                Ui.Text( check.Level == CheckLevel.Note ? "i" : "!", "check-mark " + level ),
                Ui.Box( "check-words",
                    Ui.Text( Texts.Get( "check." + check.Id, check.Values ), "text strong" ),
                    Ui.Text( Texts.Get( "check." + check.Id + ".why", check.Values ), "text dim" ) ) );
            if ( check.Fix != null ) row.Add( Ui.Button( Texts.Get( "check." + check.Id + ".fix" ), check.Fix, "button small" ) );
            return row;
        }
    }
}
