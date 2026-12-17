using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRChatToSbox
{
    // What most people never open: the options, the export into an s&box project and the one to an avatar server
    public sealed partial class ExportWindow
    {
        private const double PollEvery = 2.0;
        private static readonly int[] TextureSizes = { 512, 1024, 2048, 4096, 8192 };
        private static readonly Destination[] Places = { Destination.Game, Destination.Project, Destination.Server };
        private static readonly string[] Visibilities = { "private", "public" };

        private PopupField<string> largestTexture;
        private bool updateProjectFiles;

        private string server;
        private int visibility;
        private AvatarServer.PendingLink pendingLink;
        private double nextPoll;
        private string serverMessage;
        private List<ServerAvatar> serverAvatars;
        private string serverAvatarsOf;
        private string serverAvatarId;

        // Counts up when the server's part has to be drawn again
        private int serverDrawn;

        private VisualElement AdvancedFold()
        {
            var sizes = TextureSizes.Select( s => s.ToString() ).ToList();
            if ( !sizes.Contains( choices.MaxTextureSize.ToString() ) ) sizes.Add( choices.MaxTextureSize.ToString() );
            largestTexture = Ui.Choice( Texts.Get( "option.texture" ), Texts.Get( "option.texture.hint" ), sizes, sizes.IndexOf( choices.MaxTextureSize.ToString() ), i => SetTextureSize( int.Parse( sizes[i] ) ) );

            var optimizers = Option( "optimizers", choices.RunOptimizers, v => choices.RunOptimizers = v );
            optimizers.SetEnabled( choices.RunBuildTools );

            return Ui.Fold( Texts.Get( "advanced" ), "advanced",
                Ui.Text( Texts.Get( "advanced.place" ), "text strong" ),
                Ui.Segments( new[] { Texts.Get( "place.game" ), Texts.Get( "place.project" ), Texts.Get( "place.server" ) }, Array.IndexOf( Places, destination ), i => SetDestination( Places[i] ) ),
                Ui.Text( Texts.Get( "place." + destination.ToString().ToLowerInvariant() + ".what" ), "text dim" ),
                Ui.Text( Texts.Get( "advanced.options" ), "text strong gap" ),
                Ui.Field( Texts.Get( "option.name" ), Texts.Get( "option.name.hint" ), choices.Name, value =>
                {
                    choices.Name = AvatarExporter.CleanName( value );
                    serverAvatarsOf = null;
                    Remember();
                    Draw();
                } ),
                largestTexture,
                destination == Destination.Project ? null : Option( "toggles", choices.ExportToggles, v =>
                {
                    choices.ExportToggles = v;
                    EditorApplication.delayCall += RefreshToggles;
                } ),
                Option( "build", choices.RunBuildTools, v =>
                {
                    choices.RunBuildTools = v;
                    optimizers.SetEnabled( v );
                } ),
                optimizers,
                Option( "defaults", choices.ApplyDefaultToggles, v => choices.ApplyDefaultToggles = v ),
                Option( "shapes", choices.ExportBlendShapes, v => choices.ExportBlendShapes = v ),
                Option( "picture", choices.TakePicture, v => choices.TakePicture = v ),
                destination != Destination.Project ? null : Option( "update", updateProjectFiles, v => updateProjectFiles = v ),
                Ui.Button( Texts.Get( "advanced.reset" ), () =>
                {
                    choices.Forget( avatar );
                    SetAvatar( avatar );
                }, "link left" ) );
        }

        private Toggle Option( string name, bool value, Action<bool> changed )
        {
            return Ui.Check( Texts.Get( "option." + name ), Texts.Get( "option." + name + ".hint" ), value, v =>
            {
                changed( v );
                Remember();
            } );
        }

        private void SetDestination( Destination chosen )
        {
            destination = chosen;
            EditorPrefs.SetInt( DestinationPref, (int)chosen );
            Draw();
        }

        // ------------------------------------------------------------------------------------------------------------
        // Into an s&box project

        private void DrawProject( VisualElement into )
        {
            var field = Ui.Field( Texts.Get( "project.folder" ), Texts.Get( "project.folder.hint" ), project, SetProject );
            into.Add( Ui.Box( "row", field, Ui.Button( Texts.Get( "browse" ), () =>
            {
                var chosen = EditorUtility.OpenFolderPanel( Texts.Get( "project.folder.hint" ), project, "" );
                if ( !string.IsNullOrEmpty( chosen ) ) SetProject( chosen );
            }, "button small" ) ) );

            var ready = AvatarExporter.FindAssetsFolder( project ) != null;
            into.Add( Ui.Text( ready ? Texts.Get( "project.into", choices.Name ) : Texts.Get( "project.missing" ), "text dim" ) );
        }

        private void SetProject( string folder )
        {
            project = ( folder ?? "" ).Trim();
            EditorPrefs.SetString( ProjectPref, project );
            RefreshState();
        }

        // ------------------------------------------------------------------------------------------------------------
        // To an avatar server

        private bool ServerReady => AvatarServer.CleanUrl( server, out _ ) is string url && AvatarServer.Token( url ) != null;

        private void RedrawServer()
        {
            serverDrawn++;
            RefreshState();
        }

        private void DrawServer( VisualElement into )
        {
            into.Add( Ui.Field( Texts.Get( "server.address" ), Texts.Get( "server.address.hint" ), server, value =>
            {
                server = ( value ?? "" ).Trim();
                EditorPrefs.SetString( ServerPref, server );
                pendingLink = null;
                serverMessage = null;
                serverAvatarsOf = null;
                RedrawServer();
            } ) );

            var url = AvatarServer.CleanUrl( server, out var problem );
            if ( url == null )
            {
                into.Add( Ui.Text( problem ?? Texts.Get( "server.what" ), problem != null ? "text bad" : "text dim" ) );
                return;
            }

            if ( AvatarServer.Token( url ) == null )
            {
                DrawLink( into, url );
                return;
            }

            var player = AvatarServer.LinkedPlayer( url );
            into.Add( Ui.Box( "row",
                Ui.Text( player != 0 ? Texts.Get( "server.linked_as", player ) : Texts.Get( "server.linked" ), "text dim grow" ),
                Ui.Button( Texts.Get( "server.unlink" ), () =>
                {
                    AvatarServer.Unlink( url );
                    serverAvatarsOf = null;
                    RedrawServer();
                }, "link" ) ) );

            DrawTarget( into, url );
            into.Add( Ui.Field( Texts.Get( "server.name" ), Texts.Get( "server.name.hint" ), choices.ServerName, value =>
            {
                choices.ServerName = value;
                Remember();
            } ) );
            into.Add( Ui.Choice( Texts.Get( "server.who" ), null, new List<string> { Texts.Get( "server.private" ), Texts.Get( "server.public" ) }, visibility, i => visibility = i ) );

            if ( !string.IsNullOrEmpty( serverMessage ) ) into.Add( Ui.Text( serverMessage, "text bad" ) );
            into.Add( Ui.Text( Texts.Get( "server.rights" ), "text dim" ) );
        }

        // Unity shows a code, the player types it in the game: the exporter never sees a Steam account
        private void DrawLink( VisualElement into, string url )
        {
            if ( pendingLink != null && pendingLink.Url == url )
            {
                var code = pendingLink.Code;
                into.Add( Ui.Text( Texts.Get( "server.code" ) ) );
                into.Add( Ui.Text( code, "code" ) );
                into.Add( Ui.Box( "links",
                    Ui.Button( Texts.Get( "server.copy_code" ), () => EditorGUIUtility.systemCopyBuffer = code, "button small" ),
                    Ui.Button( Texts.Get( "cancel" ), () =>
                    {
                        pendingLink = null;
                        RedrawServer();
                    }, "button small" ) ) );
                return;
            }

            if ( !string.IsNullOrEmpty( serverMessage ) ) into.Add( Ui.Text( serverMessage, "text bad" ) );
            into.Add( Ui.Text( Texts.Get( "server.not_linked" ) ) );
            into.Add( Ui.Button( Texts.Get( "server.link" ), () =>
            {
                try
                {
                    pendingLink = AvatarServer.StartLink( url );
                    nextPoll = EditorApplication.timeSinceStartup + PollEvery;
                    serverMessage = null;
                }
                catch ( AvatarServerException e )
                {
                    serverMessage = e.Message;
                }

                RedrawServer();
            }, "button" ) );
        }

        private void PollLink()
        {
            if ( pendingLink == null || EditorApplication.timeSinceStartup < nextPoll ) return;
            nextPoll = EditorApplication.timeSinceStartup + PollEvery;

            try
            {
                if ( !AvatarServer.FinishLink( pendingLink ) ) return;
                serverMessage = null;
                serverAvatarsOf = null;
            }
            catch ( AvatarServerException e )
            {
                serverMessage = e.Message;
            }

            pendingLink = null;
            RedrawServer();
        }

        // Which avatar of the server this export becomes: a new one, or the next version of one the player has
        private void DrawTarget( VisualElement into, string url )
        {
            var key = url + "|" + choices.Name;
            if ( serverAvatarsOf != key )
            {
                serverAvatarsOf = key;
                serverAvatars = null;
                serverMessage = null;

                try
                {
                    serverAvatars = AvatarServer.Mine( url );
                    var remembered = AvatarServer.RememberedAvatar( url, choices.Name );
                    PickServerAvatar( serverAvatars.FirstOrDefault( a => a.id == remembered ) );
                }
                catch ( AvatarServerException e )
                {
                    serverMessage = e.Message;

                    // The link ran out: the next drawing asks for a new one
                    if ( e.Code == "no_session" )
                    {
                        AvatarServer.Unlink( url );
                        EditorApplication.delayCall += RedrawServer;
                    }
                }
            }

            var avatars = serverAvatars ?? new List<ServerAvatar>();
            var labels = avatars.Select( a => Texts.Get( a.disabled ? "server.replace.disabled" : "server.replace", a.name, a.version, a.id ) ).ToList();
            labels.Insert( 0, Texts.Get( "server.new" ) );

            into.Add( Ui.Box( "row",
                Ui.Choice( Texts.Get( "server.as" ), null, labels, avatars.FindIndex( a => a.id == serverAvatarId ) + 1, i =>
                {
                    PickServerAvatar( i > 0 ? avatars[i - 1] : null );
                    EditorApplication.delayCall += RedrawServer;
                } ),
                Ui.Button( Texts.Get( "refresh" ), () =>
                {
                    serverAvatarsOf = null;
                    RedrawServer();
                }, "button small" ) ) );
        }

        private void PickServerAvatar( ServerAvatar picked )
        {
            serverAvatarId = picked?.id;
            if ( picked != null ) visibility = Mathf.Max( 0, Array.IndexOf( Visibilities, picked.visibility ) );
        }
    }
}
