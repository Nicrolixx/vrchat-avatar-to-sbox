using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>The steps of an export, in their order.</summary>
    public enum ExportStep
    {
        Build,
        Read,
        Model,
        Materials,
        Write,
        Picture,
        HandOver,
    }

    /// <summary>
    /// The progress bar of an export, and its Cancel button. The export runs in one go, so the button is looked at when a
    /// step reports: in between (VRChat's build tools, a large mesh) it has to wait.
    /// </summary>
    internal static class ExportProgress
    {
        // Where each step starts, from what the steps of a large avatar take
        private static readonly float[] Starts = { 0.02f, 0.4f, 0.45f, 0.55f, 0.8f, 0.92f, 0.95f, 1f };

        /// <summary>Called with each report, also without a window: an automated test looks, cancels or throws here.</summary>
        internal static Action<ExportStep, float> Watch;

        /// <summary>Shows a step, and stops the export with an <see cref="OperationCanceledException"/> when the person asked to.</summary>
        /// <param name="within">How far the step is, 0 to 1.</param>
        public static void Report( ExportStep step, string detail = null, float within = 0f )
        {
            Watch?.Invoke( step, within );
            if ( Application.isBatchMode ) return;

            var number = (int)step;
            var text = Texts.Get( "progress.step", number + 1, Starts.Length - 1, Texts.Get( "progress." + step ) );
            if ( !string.IsNullOrEmpty( detail ) ) text += ": " + detail;

            var amount = Mathf.Lerp( Starts[number], Starts[number + 1], within );
            if ( EditorUtility.DisplayCancelableProgressBar( Texts.Get( "progress.title" ), text, amount ) ) throw new OperationCanceledException();
        }

        public static void Clear()
        {
            if ( !Application.isBatchMode ) EditorUtility.ClearProgressBar();
        }
    }

    /// <summary>
    /// What an export needs only while it runs: the copy of the avatar and a folder of temporary files. Both are gone when
    /// it ends, however it ends. Should Unity load the editor's code again in the middle, the next load takes them away.
    /// </summary>
    internal sealed class ExportWorkspace : IDisposable
    {
        private const string CopyKey = "VRChatToSbox.Copy";
        private const string Root = "Temp/VRChatToSbox";

        /// <summary>A folder of this export alone, made when first asked for.</summary>
        public string Folder
        {
            get
            {
                if ( folder == null )
                {
                    folder = Path.GetFullPath( Path.Combine( Root, Guid.NewGuid().ToString( "N" ) ) );
                    Directory.CreateDirectory( folder );
                }

                return folder;
            }
        }

        private string folder;
        private GameObject copy;

        public GameObject Copy
        {
            get => copy;
            set
            {
                copy = value;
                SessionState.SetInt( CopyKey, value != null ? value.GetInstanceID() : 0 );
            }
        }

        public void Dispose()
        {
            if ( copy != null ) UnityEngine.Object.DestroyImmediate( copy );
            copy = null;
            SessionState.EraseInt( CopyKey );
            if ( folder != null ) Delete( folder );
            folder = null;
            ExportProgress.Clear();
        }

        private static void Delete( string path )
        {
            try
            {
                if ( Directory.Exists( path ) ) Directory.Delete( path, true );
            }
            catch ( Exception e ) when ( e is IOException || e is UnauthorizedAccessException )
            {
                // Something holds a file: Unity empties its Temp folder when it closes
            }
        }

        [InitializeOnLoadMethod]
        private static void AfterReload()
        {
            var left = SessionState.GetInt( CopyKey, 0 );
            if ( left == 0 ) return;

            SessionState.EraseInt( CopyKey );
            Delete( Root );
            ExportProgress.Clear();
            // Now and not with delayCall: a tool that throws there keeps the calls after its own from running
            if ( EditorUtility.InstanceIDToObject( left ) is GameObject forgotten ) UnityEngine.Object.DestroyImmediate( forgotten );
        }
    }
}
