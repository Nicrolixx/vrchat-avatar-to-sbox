using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRChatToSbox
{
    // The page after an export
    public sealed partial class ExportWindow
    {
        private PictureBox resultPicture;
        private PictureView resultView;

        private void DrawResult( VisualElement root )
        {
            var scroll = new ScrollView( ScrollViewMode.Vertical );
            scroll.AddToClassList( "page" );
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            root.Add( scroll );

            if ( report.Success ) DrawSuccess( scroll );
            else DrawFailure( scroll );

            scroll.Add( Details() );
            root.Add( Ui.Box( "footer", Ui.Button( Texts.Get( "result.back" ), () =>
            {
                CloseReport();
                Draw();
            }, "button big" ) ) );
        }

        private void DrawSuccess( VisualElement page )
        {
            page.Add( Ui.Box( "banner good", Ui.Text( "✓", "banner-mark good" ), Ui.Text( Texts.Get( "result.done", avatar != null ? avatar.name : choices.Name ), "banner-title" ) ) );

            var numbers = Ui.Box( "numbers" );
            void Number( string what, string value ) => numbers.Add( Ui.Box( "number-row", Ui.Text( Texts.Get( what ), "text dim grow" ), Ui.Text( value, "text strong" ) ) );
            if ( report.Size > 0 ) Number( "result.size", Texts.Size( report.Size ) );
            Number( "result.triangles", Texts.Number( report.Triangles ) );
            Number( "result.meshes", Texts.Number( report.Meshes ) );
            Number( "result.materials", Texts.Number( report.Materials ) );
            Number( "result.bones", Texts.Number( report.Bones ) );
            Number( "result.shapes", Texts.Number( report.BlendShapes ) );
            Number( "result.physbones", Texts.Number( report.PhysBones ) );

            var left = ResultPicture();
            page.Add( Ui.Card( null, null, Ui.Box( "avatar", left, Ui.Box( "avatar-right", numbers ) ) ) );
            page.Add( Next() );
            page.Add( Approximated() );
        }

        // The built avatar, in the outfit it loads with: it can be turned and taken again as long as this page is there
        private VisualElement ResultPicture()
        {
            if ( report.Picture == null && report.Studio == null ) return null;

            resultView = new PictureView { Angle = choices.Picture.Angle, Bust = choices.Picture.Bust, File = choices.Picture.File };
            resultPicture = new PictureBox();
            var tools = Ui.Box( "picture-tools" );
            var use = Ui.Button( Texts.Get( "picture.use" ), null, "button small" );
            use.clicked += () =>
            {
                UseResultPicture();
                use.text = Texts.Get( "picture.used" );
                use.SetEnabled( false );
            };
            use.style.display = DisplayStyle.None;

            void Changed()
            {
                use.text = Texts.Get( "picture.use" );
                use.SetEnabled( true );
                use.style.display = DisplayStyle.Flex;
            }

            void Tools()
            {
                tools.Clear();
                if ( report.Studio != null && string.IsNullOrEmpty( resultView.File ) )
                {
                    tools.Add( Framing( resultView, () =>
                    {
                        resultPicture.Redraw();
                        Changed();
                        Tools();
                    } ) );
                }

                tools.Add( use );
            }

            resultPicture.tooltip = Texts.Get( "picture.hint" );
            resultPicture.Turned = Changed;
            resultPicture.Show( report.Studio, resultView, "" );
            Tools();
            return Ui.Box( "avatar-left", resultPicture, tools );
        }

        private void UseResultPicture()
        {
            var png = report.Studio?.Png( resultView );
            if ( png == null ) return;

            try
            {
                if ( report.Game is { IsSandbox: true } ) { /* The addon shows no pictures: it is only kept for the next export */ }
                else if ( report.Game != null ) GameFolder.SetPicture( report.Game, choices.Name, AvatarPicture.AsJpeg( png ) );
                else if ( report.Uploaded != null ) AvatarServer.SetPicture( server, report.Uploaded.id, AvatarPicture.AsJpeg( png ), "image/jpeg" );
                else File.WriteAllBytes( Path.Combine( report.OutputFolder, AvatarPicture.FileName ), png );

                report.Picture = png;
                choices.Picture = resultView;
                Remember();
            }
            catch ( Exception e ) when ( e is IOException || e is UnauthorizedAccessException || e is AvatarServerException )
            {
                EditorUtility.DisplayDialog( "VRChat to s&box", Texts.Get( "problem.file", e.Message ), "OK" );
            }
        }

        // ------------------------------------------------------------------------------------------------------------

        // What the person does now
        private VisualElement Next()
        {
            if ( report.Game != null )
            {
                var game = report.Game;
                var open = GameFolder.IsSboxRunning();
                return Ui.Card( null, Texts.Get( "next" ),
                    Ui.Text( Texts.Get( game.IsSandbox ? "next.sandbox" : open ? "next.game.open" : "next.game", game.Title ) ),
                    Ui.Text( Texts.Get( game.IsSandbox ? "next.sandbox.server" : "next.game.publish" ), "text dim" ),
                    Ui.Box( "links",
                        open ? null : Ui.Button( Texts.Get( "next.start", game.Title ), () => GameFolder.Start( game ), "button primary" ),
                        ShowFolder() ) );
            }

            if ( report.Uploaded != null )
            {
                var number = report.Uploaded.id;
                return Ui.Card( null, Texts.Get( "next" ),
                    Ui.Text( Texts.Get( "next.server" ) ),
                    Ui.Text( number, "code" ),
                    Ui.Box( "links", Ui.Button( Texts.Get( "next.copy_number" ), () => EditorGUIUtility.systemCopyBuffer = number, "button" ) ) );
            }

            return Ui.Card( null, Texts.Get( "next" ), Ui.Text( Texts.Get( "next.project" ) ), Ui.Box( "links", ShowFolder() ) );
        }

        private VisualElement ShowFolder()
        {
            var shown = report.OutputFile ?? report.OutputFolder;
            return Ui.Button( Texts.Get( "next.folder" ), () =>
            {
                // The game deletes the file once the avatar is published
                var path = File.Exists( shown ) || Directory.Exists( shown ) ? shown : report.OutputFolder;
                if ( Directory.Exists( path ) || File.Exists( path ) ) EditorUtility.RevealInFinder( path );
            }, "button" );
        }

        private VisualElement Approximated()
        {
            var materials = ReportText.Approximations( report );
            var others = ReportText.OtherWarnings( report );
            if ( materials.Count + others.Count == 0 ) return Ui.Card( null, null, Ui.Text( Texts.Get( "result.exact" ) ) );

            var rows = new List<VisualElement> { Ui.Text( Texts.Get( "result.approximated.why" ), "text dim" ) };
            rows.AddRange( others.Select( line => Ui.Text( line, "text entry" ) ) );
            rows.AddRange( materials.Select( m => Ui.Box( "entry", Ui.Text( m.Key, "text strong" ), Ui.Text( string.Join( "\n", m.Value ), "text dim" ) ) ) );
            return Ui.Box( "card", Ui.Fold( Texts.Get( materials.Count == 0 ? "result.remarks" : materials.Count == 1 ? "result.approximated.one" : "result.approximated", materials.Count ), "approximated", rows.ToArray() ) );
        }

        private void DrawFailure( VisualElement page )
        {
            page.Add( Ui.Box( "banner bad", Ui.Text( "!", "banner-mark bad" ), Ui.Text( Texts.Get( "result.failed" ), "banner-title" ) ) );
            var card = Ui.Card( null, null );
            foreach ( var line in ReportText.Problems( report ) ) card.Add( Ui.Text( line, "text entry" ) );
            card.Add( Ui.Text( Texts.Get( "result.failed.safe" ), "text dim" ) );
            page.Add( card );
        }

        private VisualElement Details()
        {
            var text = ReportText.Full( report );
            return Ui.Fold( Texts.Get( "result.details" ), "details",
                Ui.Button( Texts.Get( "result.copy" ), () => EditorGUIUtility.systemCopyBuffer = text, "link left" ),
                Ui.Text( text, "log" ) );
        }
    }
}
