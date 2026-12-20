using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRChatToSbox
{
    /// <summary>
    /// Tools > VRChat to s&amp;box > Export Avatar: the avatar, what is exported of it, where it goes, and one button. This
    /// file is the window itself; its pages are in ExportWindow.Main.cs, ExportWindow.Advanced.cs and ExportWindow.Result.cs,
    /// its words in Texts.cs.
    ///
    /// Looking at an avatar changes nothing: not the scene, not the project, not even the undo history.
    /// </summary>
    public sealed partial class ExportWindow : EditorWindow
    {
        private const string ProjectPref = "VRChatToSbox.SboxProject";
        private const string DestinationPref = "VRChatToSbox.Destination";
        private const string ServerPref = "VRChatToSbox.Server.Url";
        private const string GamePref = "VRChatToSbox.Game.Folder";
        private const string WelcomedPref = "VRChatToSbox.Welcomed";
        private const string Manual = "https://github.com/Nicrolixx/vrchat-avatar-to-sbox#readme";

        private const double LookEvery = 1.0;

        [SerializeField] private GameObject avatar;

        private AvatarChoices choices;
        private Destination destination;
        private string project;
        private List<SboxGame> games;
        private string gameFolder;

        private List<GameObject> found = new List<GameObject>();
        private AvatarFacts facts;
        private AvatarStudio studio;
        private bool studioFailed;
        private ExportReport report;

        private bool factsOld = true;
        private double nextLook;
        private bool running;

        [MenuItem( "Tools/VRChat to s&box/Export Avatar", false, 0 )]
        public static void Open() => OpenOn( null );

        [MenuItem( "Tools/VRChat to s&box/Documentation", false, 20 )]
        private static void OpenManual() => Application.OpenURL( Manual );

        [MenuItem( "GameObject/Export avatar to s&box", false, 30 )]
        private static void OpenOnSelected( MenuCommand command )
        {
            OpenOn( AvatarFacts.AvatarOf( command.context as GameObject ) ?? AvatarFacts.AvatarOf( Selection.activeGameObject ) );
        }

        [MenuItem( "GameObject/Export avatar to s&box", true )]
        private static bool CanOpenOnSelected() => AvatarFacts.AvatarOf( Selection.activeGameObject ) != null;

        internal static ExportWindow OpenOn( GameObject chosen )
        {
            var window = GetWindow<ExportWindow>( false, "VRChat to s&box" );
            window.minSize = new Vector2( 400f, 480f );
            window.Show();
            if ( chosen != null ) window.SetAvatar( chosen );
            return window;
        }

        // ------------------------------------------------------------------------------------------------------------

        private void OnEnable()
        {
            project = EditorPrefs.GetString( ProjectPref, "" );
            destination = (Destination)Mathf.Clamp( EditorPrefs.GetInt( DestinationPref, (int)Destination.Game ), 0, 2 );
            gameFolder = EditorPrefs.GetString( GamePref, "" );
            server = EditorPrefs.GetString( ServerPref, "" );

            found = AvatarFacts.FindInScenes();
            if ( avatar == null ) avatar = AvatarFacts.AvatarOf( Selection.activeGameObject );
            if ( avatar == null ) avatar = found.FirstOrDefault();
            choices = AvatarChoices.Load( avatar );

            EditorApplication.hierarchyChanged += Outdate;
            EditorApplication.projectChanged += Outdate;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watch;
            UpdateCheck.Changed += Outdate;
            UpdateCheck.Look();
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Outdate;
            EditorApplication.projectChanged -= Outdate;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.update -= Watch;
            UpdateCheck.Changed -= Outdate;

            CloseStudio();
            CloseReport();
        }

        private void OnPlayMode( PlayModeStateChange change )
        {
            CloseStudio();
            Outdate();
        }

        private void Outdate() => factsOld = true;

        // The game may have been started, or a game's folder moved, while another window had the keyboard
        private void OnFocus() => games = null;

        private void CreateGUI() => Draw();

        // Pages are built anew when they change; what changes within one is refreshed in place
        private void Draw()
        {
            rootVisualElement.Clear();
            Ui.AddStyles( rootVisualElement );
            ForgetMain();

            rootVisualElement.Add( TopBar() );
            if ( report != null ) DrawResult( rootVisualElement );
            else if ( !EditorPrefs.GetBool( WelcomedPref, false ) ) DrawWelcome( rootVisualElement );
            else DrawMain( rootVisualElement );
        }

        private VisualElement TopBar()
        {
            var other = Texts.Language == Texts.French ? Texts.English : Texts.French;
            return Ui.Box( "top",
                Ui.Text( "VRChat to s&box", "top-title" ),
                Ui.Text( AvatarExporter.Version, "top-version" ),
                Ui.Box( "spacer" ),
                Ui.Button( other == Texts.French ? "Français" : "English", () => SetLanguage( other ), "link" ),
                Ui.Button( Texts.Get( "help" ), OpenManual, "link" ) );
        }

        private void SetLanguage( string language )
        {
            Texts.Language = language;
            Draw();
        }

        private void DrawWelcome( VisualElement root )
        {
            root.Add( Ui.Box( "welcome",
                Ui.Text( Texts.Get( "welcome.title" ), "welcome-title" ),
                Ui.Box( "welcome-line", Ui.Text( "1", "number" ), Ui.Text( Texts.Get( "welcome.1" ), "welcome-text" ) ),
                Ui.Box( "welcome-line", Ui.Text( "2", "number" ), Ui.Text( Texts.Get( "welcome.2" ), "welcome-text" ) ),
                Ui.Box( "welcome-line", Ui.Text( "3", "number" ), Ui.Text( Texts.Get( "welcome.3" ), "welcome-text" ) ),
                Ui.Button( Texts.Get( "welcome.start" ), () =>
                {
                    EditorPrefs.SetBool( WelcomedPref, true );
                    Draw();
                }, "button primary big" ) ) );
        }

        // ------------------------------------------------------------------------------------------------------------

        // Looked at once a second at most, and read again only when something changed: a large avatar takes a moment
        private void Watch()
        {
            PollLink();
            if ( running || report != null || checkList == null || EditorApplication.timeSinceStartup < nextLook ) return;

            if ( factsOld ) Look();
            RefreshState();
            nextLook = EditorApplication.timeSinceStartup + LookEvery;
        }

        private void Look()
        {
            factsOld = false;
            found = AvatarFacts.FindInScenes();
            if ( avatar == null && ( found.Count > 0 || facts != null ) )
            {
                // Its scene was closed, or it was deleted
                SetAvatar( found.FirstOrDefault() );
                factsOld = false;
            }

            var inScene = avatar != null && avatar.scene.IsValid();
            facts = inScene ? AvatarFacts.Read( avatar ) : null;
            if ( studio == null && !studioFailed ) OpenStudio();
            RefreshAvatar();
        }

        private void SetAvatar( GameObject value )
        {
            CloseReport();
            CloseStudio();
            avatar = value;
            choices = AvatarChoices.Load( value );
            facts = null;
            serverAvatarsOf = null;
            factsOld = true;
            nextLook = 0;
            Draw();
        }

        private void Remember() => choices.Save( avatar );

        private void OpenStudio()
        {
            CloseStudio();
            if ( avatar == null || !avatar.scene.IsValid() || EditorApplication.isPlayingOrWillChangePlaymode ) return;

            try
            {
                studio = AvatarStudio.Open( avatar );
            }
            catch ( Exception e )
            {
                Debug.LogException( e );
            }

            studioFailed = studio == null;
        }

        private void CloseStudio()
        {
            picture?.Show( null, null, null );
            studio?.Dispose();
            studio = null;
            studioFailed = false;
        }

        private void CloseReport()
        {
            resultPicture?.Show( null, null, null );
            resultPicture = null;
            report?.Studio?.Dispose();
            report = null;
        }

        // ------------------------------------------------------------------------------------------------------------

        private AvatarChecks.Situation Now() => new AvatarChecks.Situation
        {
            Avatar = avatar,
            Facts = facts,
            Choices = choices,
            Destination = destination,
            Game = PickedGame,
            ProjectAssets = AvatarExporter.FindAssetsFolder( project ),
            ServerReady = ServerReady,
            PickGame = BrowseGame,
            UseLightTextures = () => SetTextureSize( 1024 ),
        };

        private ExportSettings Settings()
        {
            var settings = choices.ToSettings( avatar );
            settings.KeepStudio = true;
            switch ( destination )
            {
                case Destination.Game:
                    settings.Game = PickedGame;
                    settings.ShowInGame = true;
                    break;

                case Destination.Project:
                    settings.SboxAssetsFolder = AvatarExporter.FindAssetsFolder( project );
                    settings.UpdateProjectFiles = updateProjectFiles;
                    break;

                case Destination.Server:
                    settings.ServerUrl = server;
                    settings.ServerAvatarId = serverAvatarId;
                    settings.ServerVisibility = Visibilities[visibility];
                    settings.ServerName = choices.ServerName;
                    break;
            }

            return settings;
        }

        /// <summary>What the large button does.</summary>
        internal void Export()
        {
            if ( running || avatar == null ) return;

            // The scene may have changed since the last look
            facts = avatar.scene.IsValid() ? AvatarFacts.Read( avatar ) : null;
            if ( AvatarChecks.Run( Now() ).Any( c => c.Level == CheckLevel.Blocking ) )
            {
                RefreshState();
                return;
            }

            Remember();
            CloseReport();
            running = true;
            try
            {
                report = AvatarExporter.Export( Settings() );
            }
            finally
            {
                running = false;
            }

            if ( report.Success && report.Size > 0 )
            {
                choices.LastSize = report.Size;
                choices.LastTextureSize = choices.MaxTextureSize;
                Remember();
            }

            // Stopped on purpose: back to where it was, there is nothing to read
            if ( report.Cancelled ) CloseReport();
            serverAvatarsOf = null;
            Draw();
        }
    }
}
