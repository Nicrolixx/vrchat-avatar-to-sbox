using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRChatToSbox
{
    /// <summary>The pieces the window is made of. Their looks are in UI/ExportWindow.uss.</summary>
    internal static class Ui
    {
        // The style sheet keeps its id in both kinds of install
        private const string StyleSheetId = "8b0d3b6a5c5e4b0f9f1c2d7a6e3f4b51";

        public static void AddStyles( VisualElement root )
        {
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>( AssetDatabase.GUIDToAssetPath( StyleSheetId ) );
            // Unity's own sheets are on the same element: they hold the fonts, they stay
            if ( sheet != null && !root.styleSheets.Contains( sheet ) ) root.styleSheets.Add( sheet );
            root.AddToClassList( "v2s" );
            root.EnableInClassList( "v2s-dark", EditorGUIUtility.isProSkin );
            root.EnableInClassList( "v2s-light", !EditorGUIUtility.isProSkin );
        }

        public static VisualElement Box( string classes, params VisualElement[] children )
        {
            var box = new VisualElement();
            foreach ( var name in classes.Split( ' ' ) ) box.AddToClassList( name );
            foreach ( var child in children )
            {
                if ( child != null ) box.Add( child );
            }

            return box;
        }

        public static Label Text( string text, string classes = "text" )
        {
            var label = new Label( text ) { enableRichText = false };
            foreach ( var name in classes.Split( ' ' ) ) label.AddToClassList( name );
            return label;
        }

        public static Button Button( string text, Action pressed, string classes = "button" )
        {
            var button = new Button( pressed ) { text = text };
            foreach ( var name in classes.Split( ' ' ) ) button.AddToClassList( name );
            return button;
        }

        /// <summary>A card: its number, its title, what is in it.</summary>
        public static VisualElement Card( string number, string title, params VisualElement[] children )
        {
            var card = Box( "card" );
            if ( title != null )
            {
                card.Add( Box( "card-head", number != null ? Text( number, "number" ) : null, Text( title, "card-title" ) ) );
            }

            foreach ( var child in children )
            {
                if ( child != null ) card.Add( child );
            }

            return card;
        }

        public static Toggle Check( string text, string hint, bool value, Action<bool> changed )
        {
            var toggle = new Toggle { text = text, value = value, tooltip = hint };
            toggle.AddToClassList( "check" );
            toggle.RegisterValueChangedCallback( e =>
            {
                e.StopPropagation();
                changed( e.newValue );
            } );
            return toggle;
        }

        public static TextField Field( string label, string hint, string value, Action<string> changed )
        {
            var field = new TextField( label ) { value = value ?? "", tooltip = hint, isDelayed = true };
            field.AddToClassList( "field" );
            field.RegisterValueChangedCallback( e => changed( e.newValue ) );
            return field;
        }

        public static PopupField<string> Choice( string label, string hint, List<string> choices, int index, Action<int> changed )
        {
            // A popup is told apart by its text: two choices of the same name get a mark
            for ( var i = 0; i < choices.Count; i++ )
            {
                // A "/" would open a sub menu
                choices[i] = choices[i].Replace( '/', '∕' );
                while ( choices.IndexOf( choices[i] ) < i ) choices[i] += " ";
            }

            var popup = new PopupField<string>( label, choices, Mathf.Clamp( index, 0, choices.Count - 1 ) ) { tooltip = hint };
            popup.AddToClassList( "field" );
            popup.RegisterValueChangedCallback( e => changed( choices.IndexOf( e.newValue ) ) );
            return popup;
        }

        /// <summary>Two or three choices side by side, the picked one lit.</summary>
        public static VisualElement Segments( string[] names, int picked, Action<int> changed )
        {
            var row = Box( "segments" );
            for ( var i = 0; i < names.Length; i++ )
            {
                var number = i;
                var button = Button( names[i], () => changed( number ), i == picked ? "segment picked" : "segment" );
                row.Add( button );
            }

            return row;
        }

        /// <summary>A heading that opens and closes what is under it. It remembers which for the session.</summary>
        public static Foldout Fold( string title, string key, params VisualElement[] children )
        {
            var state = "VRChatToSbox.Fold." + key;
            var fold = new Foldout { text = title, value = SessionState.GetBool( state, false ) };
            fold.AddToClassList( "fold" );
            fold.RegisterValueChangedCallback( e =>
            {
                if ( e.target == fold ) SessionState.SetBool( state, e.newValue );
            } );
            foreach ( var child in children )
            {
                if ( child != null ) fold.Add( child );
            }

            return fold;
        }
    }

    /// <summary>The avatar's picture: drag to turn it.</summary>
    internal sealed class PictureBox : VisualElement
    {
        private const float DegreesPerPixel = 0.6f;

        private readonly Image image = new Image { scaleMode = ScaleMode.ScaleAndCrop };
        private readonly Label empty = Ui.Text( "", "picture-empty" );
        private AvatarStudio studio;
        private PictureView view;
        private Texture2D shown;
        private Vector2 from;
        private float fromAngle;

        /// <summary>The person turned the avatar.</summary>
        public Action Turned;

        public PictureBox()
        {
            AddToClassList( "picture" );
            image.AddToClassList( "picture-image" );
            Add( image );
            Add( empty );

            RegisterCallback<PointerDownEvent>( e =>
            {
                if ( e.button != 0 || !CanTurn ) return;
                from = e.position;
                fromAngle = view.Angle;
                this.CapturePointer( e.pointerId );
            } );
            RegisterCallback<PointerMoveEvent>( e =>
            {
                if ( !this.HasPointerCapture( e.pointerId ) ) return;
                view.Angle = Mathf.Repeat( fromAngle - ( e.position.x - from.x ) * DegreesPerPixel + 180f, 360f ) - 180f;
                Redraw();
            } );
            RegisterCallback<PointerUpEvent>( e =>
            {
                if ( !this.HasPointerCapture( e.pointerId ) ) return;
                this.ReleasePointer( e.pointerId );
                if ( !Mathf.Approximately( view.Angle, fromAngle ) ) Turned?.Invoke();
            } );
            RegisterCallback<AttachToPanelEvent>( _ => Redraw() );
            RegisterCallback<DetachFromPanelEvent>( _ => Forget() );
        }

        private bool CanTurn => studio != null && view != null && string.IsNullOrEmpty( view.File );

        /// <param name="from">Where the avatar stands, or null when there is nothing to draw. The caller keeps it.</param>
        /// <param name="instead">What to write when there is no picture.</param>
        public void Show( AvatarStudio from, PictureView look, string instead )
        {
            studio = from;
            view = look;
            empty.text = instead ?? "";
            Redraw();
        }

        public void Redraw()
        {
            Forget();
            if ( view != null && !string.IsNullOrEmpty( view.File ) )
            {
                var file = AvatarPicture.FromFile( view.File );
                if ( file != null )
                {
                    shown = new Texture2D( 2, 2, TextureFormat.RGB24, false ) { hideFlags = HideFlags.HideAndDontSave };
                    shown.LoadImage( file );
                }
            }
            else if ( studio != null )
            {
                shown = studio.Draw( view, 384 );
                if ( shown != null ) shown.hideFlags = HideFlags.HideAndDontSave;
            }

            image.image = shown;
            empty.style.display = shown == null ? DisplayStyle.Flex : DisplayStyle.None;
            EnableInClassList( "turns", CanTurn );
        }

        private void Forget()
        {
            image.image = null;
            if ( shown != null ) UnityEngine.Object.DestroyImmediate( shown );
            shown = null;
        }
    }
}
