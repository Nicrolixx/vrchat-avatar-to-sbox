using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// What the game needs beside the model: which bone is which, the view point, the lip sync, the eyes and the eyelids,
    /// the PhysBones with their colliders, the constraints and the contacts.
    ///
    /// The VRChat SDK's components are read by name, so the exporter compiles without the SDK. Points and directions are
    /// written in the model's space with the avatar at rest; the game turns them into each bone's own space.
    /// </summary>
    internal sealed partial class AvatarData
    {
        public const int CurveSamples = 8;

        public Component Descriptor;
        public readonly Dictionary<HumanBodyBones, Transform> Humanoid = new Dictionary<HumanBodyBones, Transform>();
        public Vector3 ViewPosition;
        public bool HasViewPosition;
        public SkinnedMeshRenderer VisemeMesh;
        public string[] VisemeShapes;
        public SkinnedMeshRenderer EyelidMesh;
        public string BlinkShape;
        public string LookUpShape;
        public string LookDownShape;
        public Transform LeftEye;
        public Transform RightEye;

        /// <summary>The avatar's PhysBones, in the order of its description. Final once <see cref="Note"/> ran.</summary>
        public readonly List<Component> PhysBones = new List<Component>();

        private GameObject avatar;

        // Everything of the avatar, working now or not; what nothing can switch on is dropped by Note
        private readonly List<Component> allPhysBones = new List<Component>();

        private static readonly string[] VisemeNames = { "sil", "PP", "FF", "TH", "DD", "kk", "CH", "SS", "nn", "RR", "aa", "E", "ih", "oh", "ou" };

        /// <summary>Reads the avatar's humanoid bones and its VRChat components.</summary>
        public static AvatarData Collect( GameObject avatar, ExportReport report )
        {
            var data = new AvatarData { avatar = avatar };

            var animator = avatar.GetComponent<Animator>();
            if ( animator != null && animator.isHuman )
            {
                for ( var bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++ )
                {
                    var transform = animator.GetBoneTransform( bone );
                    if ( transform != null ) data.Humanoid[bone] = transform;
                }
            }

            if ( data.Humanoid.Count == 0 ) report.Warn( "The avatar has no humanoid rig: it is exported, but the game cannot animate it." );

            data.Descriptor = avatar.GetComponents<Component>().FirstOrDefault( c => c != null && c.GetType().Name == "VRCAvatarDescriptor" );
            if ( data.Descriptor != null ) data.ReadDescriptor( report );
            else report.Warn( "No VRC Avatar Descriptor on the avatar: the view point, visemes and eyelids are left out." );

            var adult = 0;
            foreach ( var component in avatar.GetComponentsInChildren<Component>( true ) )
            {
                if ( component == null || component is Transform || component is Renderer ) continue;

                List<Component> list;
                if ( HasBase( component, "VRCPhysBoneBase" ) ) list = data.allPhysBones;
                else if ( IsConstraint( component ) ) list = data.allConstraints;
                else if ( HasBase( component, "ContactBase" ) ) list = data.allContacts;
                else if ( component.GetType().Name == "VRCHeadChop" ) list = data.headChops;
                else continue;

                if ( IsEditorOnly( component.transform, avatar.transform ) ) continue;
                if ( ContentFilter.IsAdult( component.transform, avatar.transform ) || ( list == data.allContacts && HasAdultTag( component ) ) )
                {
                    adult++;
                    continue;
                }

                list.Add( component );
            }

            if ( adult > 0 ) report.Info( $"{adult} PhysBones, constraints and contacts of adult systems are left out." );
            data.Decide( null );
            return data;
        }

        private static bool IsEditorOnly( Transform transform, Transform root )
        {
            for ( var t = transform; t != null && t != root; t = t.parent )
            {
                if ( t.CompareTag( "EditorOnly" ) ) return true;
            }

            return false;
        }

        /// <summary>
        /// Keeps what works now, and what may work later. Without a <paramref name="use"/> the avatar stays as it is.
        /// </summary>
        private void Decide( AvatarUse use )
        {
            Keep( allPhysBones, PhysBones, use );
            Keep( allConstraints, Constraints, use );
            Keep( allContacts, Contacts, use );

            // A constraint is left alone when what it would move is not a part of the avatar
            Constraints.RemoveAll( c => !CanMove( ConstraintTarget( c ) ) );
            PhysBones.RemoveAll( p => !CanMove( PhysBoneRoot( p ) ) );
        }

        private bool CanMove( Transform transform ) => transform != null && transform != avatar.transform && transform.IsUnder( avatar.transform );

        private void Keep( List<Component> from, List<Component> to, AvatarUse use )
        {
            to.Clear();
            foreach ( var component in from )
            {
                if ( CanWork( component, use ) ) to.Add( component );
            }
        }

        private bool CanWork( Component component, AvatarUse use )
        {
            if ( !IsEnabled( component ) && ( use == null || !use.Components.Contains( component ) ) ) return false;

            for ( var t = component.transform; t != null && t != avatar.transform; t = t.parent )
            {
                if ( !t.gameObject.activeSelf && ( use == null || !use.Objects.Contains( t ) ) ) return false;
            }

            return true;
        }

        /// <summary>Whether a component is switched on, its object aside.</summary>
        private static bool IsEnabled( Component component )
        {
            if ( component is UnityEngine.Animations.IConstraint unity && !unity.constraintActive ) return false;
            if ( HasBase( component, "VRCConstraintBase" ) && !Reflect.Get( component, "IsActive", true ) ) return false;
            return !( component is Behaviour behaviour ) || behaviour.enabled;
        }

        /// <summary>
        /// The place of a PhysBone, a constraint or a contact in the avatar's description, -1 when it is not there. Asked
        /// after <see cref="Note"/>.
        /// </summary>
        public int PhysBoneIndex( Component component ) => PhysBones.IndexOf( component );

        public int ConstraintIndex( Component component ) => Constraints.IndexOf( component );

        public int ContactIndex( Component component ) => Contacts.IndexOf( component );

        private static bool IsActive( Component component )
        {
            if ( !component.gameObject.activeInHierarchy ) return false;
            return !( component is Behaviour behaviour ) || behaviour.enabled;
        }

        private static bool HasBase( Component component, string typeName )
        {
            for ( var type = component.GetType(); type != null; type = type.BaseType )
            {
                if ( type.Name == typeName ) return true;
            }

            return false;
        }

        private void ReadDescriptor( ExportReport report )
        {
            ViewPosition = Reflect.Get( Descriptor, "ViewPosition", Vector3.zero );
            HasViewPosition = ViewPosition != Vector3.zero;

            ReadLipSync( report );
            ReadBodyShapes();

            var eyeLook = Reflect.Get( Descriptor, "customEyeLookSettings" );
            if ( eyeLook == null || !Reflect.Get( Descriptor, "enableEyeLook", false ) ) return;

            LeftEye = Reflect.Get<Transform>( eyeLook, "leftEye" );
            RightEye = Reflect.Get<Transform>( eyeLook, "rightEye" );
            ReadEyeLook( eyeLook );

            if ( Reflect.EnumName( eyeLook, "eyelidType", "" ) != "Blendshapes" ) return;
            EyelidMesh = Reflect.Get<SkinnedMeshRenderer>( eyeLook, "eyelidsSkinnedMesh" );
            var indices = Reflect.Get<int[]>( eyeLook, "eyelidsBlendshapes" );
            var mesh = EyelidMesh != null ? EyelidMesh.sharedMesh : null;
            if ( mesh == null || indices == null ) return;

            BlinkShape = ShapeName( mesh, indices, 0 );
            LookUpShape = ShapeName( mesh, indices, 1 );
            LookDownShape = ShapeName( mesh, indices, 2 );
        }

        private static string ShapeName( Mesh mesh, int[] indices, int slot )
        {
            if ( slot >= indices.Length ) return null;
            var index = indices[slot];
            return index >= 0 && index < mesh.blendShapeCount ? mesh.GetBlendShapeName( index ) : null;
        }

        /// <summary>
        /// Notes the blend shapes the game sets by itself, and the objects whose being active it asks about. What can work at
        /// run time is known from here on: the components' places in the description are final.
        /// </summary>
        public void Note( GameObject avatar, AvatarUse use )
        {
            Decide( use );
            if ( JawShape != null ) use.AddShape( VisemeMesh, JawShape );
            foreach ( var component in Constraints.Concat( Contacts ) ) use.Watched.Add( component.transform );
            if ( VisemeShapes != null ) foreach ( var shape in VisemeShapes ) use.AddShape( VisemeMesh, shape );
            foreach ( var shape in new[] { BlinkShape, LookUpShape, LookDownShape } ) use.AddShape( EyelidMesh, shape );
            foreach ( var physBone in PhysBones ) use.Watched.Add( physBone.transform );

            if ( !string.IsNullOrEmpty( BlinkShape ) ) return;
            foreach ( var renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>( true ) )
            {
                var mesh = renderer.sharedMesh;
                if ( mesh == null ) continue;
                for ( var i = 0; i < mesh.blendShapeCount; i++ )
                {
                    if ( BlinkNames.Contains( mesh.GetBlendShapeName( i ), StringComparer.OrdinalIgnoreCase ) ) use.AddShape( renderer, mesh.GetBlendShapeName( i ) );
                }
            }
        }

        /// <summary>The transforms that must be bones of the model whether a vertex follows them or not.</summary>
        public IEnumerable<Transform> RequiredBones()
        {
            foreach ( var bone in Humanoid.Values ) yield return bone;
            if ( LeftEye != null ) yield return LeftEye;
            if ( RightEye != null ) yield return RightEye;
            foreach ( var bone in FaceBones().Concat( ConstraintBones() ).Concat( ContactBones() ) )
            {
                if ( bone != null && bone.IsUnder( avatar.transform ) ) yield return bone;
            }

            foreach ( var physBone in PhysBones )
            {
                var root = PhysBoneRoot( physBone );
                foreach ( var bone in Chain( root, Ignored( physBone ) ) ) yield return bone;
            }
        }

        /// <summary>The transforms a PhysBone leaves alone, with what hangs from them: its own list, and the chains of the other PhysBones.</summary>
        private HashSet<Transform> Ignored( Component physBone )
        {
            var ignored = new HashSet<Transform>( Reflect.List<Transform>( physBone, "ignoreTransforms" ) );
            if ( !Reflect.Get( physBone, "ignoreOtherPhysBones", true ) ) return ignored;

            var root = PhysBoneRoot( physBone );
            foreach ( var other in allPhysBones )
            {
                if ( other == physBone ) continue;
                var otherRoot = PhysBoneRoot( other );
                if ( otherRoot != root && otherRoot.IsUnder( root ) ) ignored.Add( otherRoot );
            }

            return ignored;
        }

        private static Transform PhysBoneRoot( Component physBone )
        {
            var root = Reflect.Get<Transform>( physBone, "rootTransform" );
            return root != null ? root : physBone.transform;
        }

        private static IEnumerable<Transform> Chain( Transform root, HashSet<Transform> ignored )
        {
            if ( ignored.Contains( root ) ) yield break;
            yield return root;
            foreach ( Transform child in root )
            {
                foreach ( var bone in Chain( child, ignored ) ) yield return bone;
            }
        }

        private static string V( Vector3 v ) => Num.F( v.x ) + "," + Num.F( v.y ) + "," + Num.F( v.z );

        /// <summary>The avatar file's content: a game resource the s&amp;box project reads as JSON.</summary>
        // Avatars whose eyelids are animated by a controller do not name the blend shape in the descriptor
        private static readonly string[] BlinkNames = { "blink", "blinking", "vrc.blink", "eyes_closed", "eyesclosed", "eye_close", "eyeclose", "close_eyes", "まばたき" };

        private static string GuessBlink( ModelData model )
        {
            foreach ( var wanted in BlinkNames )
            {
                foreach ( var pair in model.MorphNames )
                {
                    if ( string.Equals( pair.Key.Substring( pair.Key.IndexOf( '/' ) + 1 ), wanted, StringComparison.OrdinalIgnoreCase ) ) return model.MorphName( pair.Key );
                }
            }

            return null;
        }

        /// <param name="more">Writes what else the description holds.</param>
        public string ToJson( ModelData model, string modelPath, string displayName, ExportReport report, Action<JsonText> more = null )
        {
            var json = new JsonText();
            json.Open();
            json.Value( "Model", modelPath );
            json.Value( "DisplayName", displayName );
            json.Value( "ExporterVersion", AvatarExporter.Version );

            // The view point: where the avatar's eyes are, which sets the avatar's size in VR
            var view = ViewPosition;
            if ( !HasViewPosition )
            {
                if ( Humanoid.TryGetValue( HumanBodyBones.Head, out var head ) ) view = model.ToAvatar.MultiplyPoint3x4( head.position ) + new Vector3( 0f, 0.08f, 0.08f );
                else view = new Vector3( 0f, 1.5f, 0.1f );
            }

            json.Value( "ViewPosition", V( Coords.Position( view ) ) );

            json.OpenObject( "Bones" );
            foreach ( var pair in Humanoid.OrderBy( p => (int)p.Key ) )
            {
                var name = model.BoneName( pair.Value );
                if ( name != null ) json.Value( pair.Key.ToString(), name );
            }

            json.Close();

            // The rest pose of two bones as the model should hold them, so the game can tell a model that came out turned
            json.OpenObject( "RestPositions" );
            foreach ( var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightFoot } )
            {
                if ( !Humanoid.TryGetValue( bone, out var transform ) || !model.BoneIndex.TryGetValue( transform, out var index ) ) continue;
                json.Value( bone.ToString(), V( Coords.Position( model.Bones[index].Position ) ) );
            }

            json.Close();

            json.Value( "LeftEye", model.BoneName( LeftEye ) ?? "" );
            json.Value( "RightEye", model.BoneName( RightEye ) ?? "" );

            var visemes = new List<string>();
            if ( VisemeShapes != null )
            {
                for ( var i = 0; i < VisemeNames.Length; i++ ) visemes.Add( model.MorphName( VisemeMesh, VisemeShapes[i] ) ?? "" );
                if ( visemes.All( string.IsNullOrEmpty ) )
                {
                    report.Warn( "None of the viseme blend shapes moves a vertex of an exported mesh: no lip sync." );
                    visemes.Clear();
                }
            }

            json.Strings( "Visemes", visemes );
            json.Value( "BlinkMorph", model.MorphName( EyelidMesh, BlinkShape ) ?? GuessBlink( model ) ?? "" );
            json.Value( "LookUpMorph", model.MorphName( EyelidMesh, LookUpShape ) ?? "" );
            json.Value( "LookDownMorph", model.MorphName( EyelidMesh, LookDownShape ) ?? "" );
            json.Strings( "Morphs", model.Anonymous ? model.AllMorphNames() : model.MorphNames.Values.OrderBy( n => n, StringComparer.Ordinal ).ToList() );

            WriteFace( json, model );

            var colliders = new List<Component>();
            meshBones = null;
            json.OpenArray( "PhysBones" );
            for ( var i = 0; i < PhysBones.Count; i++ ) WritePhysBone( json, PhysBones[i], model.Anonymous ? "p" + i : PhysBones[i].name, model, colliders, report );
            json.Close();

            json.OpenArray( "Colliders" );
            for ( var i = 0; i < colliders.Count; i++ ) WriteCollider( json, colliders[i], model.Anonymous ? "c" + i : colliders[i].name, model );
            json.Close();

            WriteConstraints( json, model );
            WriteContacts( json, model );

            more?.Invoke( json );
            json.Close();
            return json.ToString();
        }

        private static float WorldScale( Transform transform )
        {
            var scale = transform.lossyScale;
            return Mathf.Max( Mathf.Abs( scale.x ), Mathf.Abs( scale.y ), Mathf.Abs( scale.z ) );
        }

        private void WritePhysBone( JsonText json, Component physBone, string name, ModelData model, List<Component> colliders, ExportReport report )
        {
            var root = PhysBoneRoot( physBone );
            var rootName = model.BoneName( root );
            // An entry is written whatever happens: the others' places would change
            if ( rootName == null ) report.Warn( $"PhysBone '{physBone.name}': its root is not a bone of the model, it does not move." );

            var ignored = Ignored( physBone );
            var chain = Chain( root, ignored ).Where( model.BoneIndex.ContainsKey ).ToList();
            var scale = WorldScale( root );

            json.OpenObject( null );
            json.Value( "Name", name );
            json.Value( "Object", model.Objects != null ? model.Objects.IndexOf( physBone.transform ) : -1 );
            json.Value( "Enabled", IsEnabled( physBone ) );
            json.Value( "Root", rootName ?? "" );
            json.Ints( "Meshes", MeshesUnder( root, model ) );
            json.Strings( "Ignore", ignored.Select( model.BoneName ).Where( n => n != null ).ToList() );
            json.Value( "Version", Reflect.EnumName( physBone, "version", "Version_1_0" ) == "Version_1_1" ? 1 : 0 );
            json.Value( "Advanced", Reflect.EnumName( physBone, "integrationType", "Simplified" ) == "Advanced" );
            json.Value( "MultiChild", Reflect.EnumName( physBone, "multiChildType", "Ignore" ) );

            // The tip added after each last bone, where the avatar stands at rest
            var endpoint = Reflect.Get( physBone, "endpointPosition", Vector3.zero );
            json.OpenObject( "Endpoints" );
            if ( endpoint != Vector3.zero )
            {
                foreach ( var bone in chain )
                {
                    var isLeaf = !bone.Cast<Transform>().Any( child => chain.Contains( child ) );
                    if ( !isLeaf ) continue;
                    var offset = model.ToAvatarRotation * bone.TransformVector( endpoint );
                    json.Value( model.BoneName( bone ), V( Coords.Position( offset ) ) );
                }
            }

            json.Close();

            Parameter( json, physBone, "Pull", "pull", 0.2f );
            Parameter( json, physBone, "Spring", "spring", 0.2f );
            Parameter( json, physBone, "Stiffness", "stiffness", 0.2f );
            Parameter( json, physBone, "Gravity", "gravity", 0f );
            Parameter( json, physBone, "GravityFalloff", "gravityFalloff", 0f );
            Parameter( json, physBone, "Immobile", "immobile", 0f );
            json.Value( "ImmobileWorld", Reflect.EnumName( physBone, "immobileType", "AllMotion" ) == "World" );

            json.Value( "Radius", Coords.Length( Reflect.Get( physBone, "radius", 0f ) * scale ) );
            json.Floats( "RadiusCurve", Num.Sample( Reflect.Get<AnimationCurve>( physBone, "radiusCurve" ), CurveSamples ) );

            json.Value( "LimitType", Reflect.EnumName( physBone, "limitType", "None" ) );
            Parameter( json, physBone, "MaxAngleX", "maxAngleX", 45f );
            Parameter( json, physBone, "MaxAngleZ", "maxAngleZ", 45f );
            json.Value( "LimitRotation", V( Reflect.Get( physBone, "limitRotation", Vector3.zero ) ) );
            foreach ( var axis in new[] { "X", "Y", "Z" } )
            {
                json.Floats( "LimitRotation" + axis + "Curve", Num.Sample( Reflect.Get<AnimationCurve>( physBone, "limitRotation" + axis + "Curve" ), CurveSamples ) );
            }

            Parameter( json, physBone, "MaxStretch", "maxStretch", 0f );
            Parameter( json, physBone, "MaxSquish", "maxSquish", 0f );
            Parameter( json, physBone, "StretchMotion", "stretchMotion", 0f );

            Permission( json, physBone, "Collide", "allowCollision", "collisionFilter" );
            Permission( json, physBone, "Grab", "allowGrabbing", "grabFilter" );
            Permission( json, physBone, "Pose", "allowPosing", "poseFilter" );
            json.Value( "SnapToHand", Reflect.Get( physBone, "snapToHand", false ) );
            json.Value( "GrabMovement", Reflect.Get( physBone, "grabMovement", 0.5f ) );
            json.Value( "Animated", Reflect.Get( physBone, "isAnimated", false ) );
            json.Value( "ResetWhenDisabled", Reflect.Get( physBone, "resetWhenDisabled", false ) );
            json.Value( "Parameter", Reflect.Get<string>( physBone, "parameter" ) ?? "" );

            var indices = new List<int>();
            // The listed colliders count whatever "Allow Collision" says: that is about the others'
            foreach ( var collider in Reflect.List<Component>( physBone, "colliders" ) )
            {
                if ( !IsActive( collider ) || !collider.transform.IsUnder( avatar.transform ) ) continue;
                var index = colliders.IndexOf( collider );
                if ( index < 0 )
                {
                    index = colliders.Count;
                    colliders.Add( collider );
                }

                indices.Add( index );
            }

            json.Ints( "Colliders", indices );
            json.Close();
        }

        // True is everybody, Other leaves the choice to a filter
        private static void Permission( JsonText json, Component physBone, string name, string field, string filterField )
        {
            var allowed = Reflect.EnumName( physBone, field, "True" );
            var filter = Reflect.Get( physBone, filterField );
            json.Value( name + "Self", allowed == "True" || ( allowed == "Other" && Reflect.Get( filter, "allowSelf", true ) ) );
            json.Value( name + "Others", allowed == "True" || ( allowed == "Other" && Reflect.Get( filter, "allowOthers", true ) ) );
        }

        private List<HashSet<int>> meshBones;

        /// <summary>The meshes that follow a bone or one under it: a PhysBone is not worth moving while none of them shows.</summary>
        private List<int> MeshesUnder( Transform root, ModelData model )
        {
            if ( meshBones == null )
            {
                meshBones = new List<HashSet<int>>();
                foreach ( var mesh in model.Meshes )
                {
                    var bones = new HashSet<int>();
                    for ( var i = 0; i < mesh.BoneIndices.Length; i++ )
                    {
                        if ( mesh.BoneWeights[i] > 0f ) bones.Add( mesh.BoneIndices[i] );
                    }

                    meshBones.Add( bones );
                }
            }

            var meshes = new List<int>();
            if ( !model.BoneIndex.TryGetValue( root, out var first ) ) return meshes;

            var under = new HashSet<int> { first };
            for ( var i = first + 1; i < model.Bones.Count; i++ )
            {
                if ( under.Contains( model.Bones[i].Parent ) ) under.Add( i );
            }

            for ( var i = 0; i < meshBones.Count; i++ )
            {
                if ( meshBones[i].Overlaps( under ) ) meshes.Add( i );
            }

            return meshes;
        }

        private static void Parameter( JsonText json, Component physBone, string name, string field, float fallback )
        {
            json.Value( name, Reflect.Get( physBone, field, fallback ) );
            json.Floats( name + "Curve", Num.Sample( Reflect.Get<AnimationCurve>( physBone, field + "Curve" ), CurveSamples ) );
        }

        private static void WriteCollider( JsonText json, Component collider, string name, ModelData model )
        {
            var root = Reflect.Get<Transform>( collider, "rootTransform" );
            if ( root == null ) root = collider.transform;
            var scale = WorldScale( root );
            var center = root.TransformPoint( Reflect.Get( collider, "position", Vector3.zero ) );
            var axis = root.rotation * Reflect.Get( collider, "rotation", Quaternion.identity ) * Vector3.up;
            var bone = model.NearestBone( root );

            json.OpenObject( null );
            json.Value( "Name", name );
            json.Value( "Bone", bone != null ? model.BoneName( bone ) : "" );
            json.Value( "Shape", Reflect.EnumName( collider, "shapeType", "Sphere" ) );
            json.Value( "Radius", Coords.Length( Reflect.Get( collider, "radius", 0.5f ) * scale ) );
            json.Value( "Height", Coords.Length( Reflect.Get( collider, "height", 2f ) * scale ) );
            json.Value( "Position", V( Coords.Position( model.ToAvatar.MultiplyPoint3x4( center ) ) ) );
            json.Value( "Axis", V( Coords.Direction( ( model.ToAvatarRotation * axis ).normalized ) ) );
            json.Value( "InsideBounds", Reflect.Get( collider, "insideBounds", false ) );
            json.Value( "BonesAsSpheres", Reflect.Get( collider, "bonesAsSpheres", false ) );
            json.Close();
        }
    }

    /// <summary>A small JSON writer: objects, arrays and plain values, indented.</summary>
    internal sealed class JsonText
    {
        private readonly StringBuilder text = new StringBuilder();
        private readonly Stack<char> closers = new Stack<char>();
        private readonly Stack<bool> first = new Stack<bool>();

        private void Begin( string name )
        {
            if ( first.Count > 0 )
            {
                if ( !first.Peek() ) text.Append( ',' );
                first.Pop();
                first.Push( false );
                text.Append( '\n' ).Append( '\t', closers.Count );
            }

            if ( name != null ) text.Append( Quote( name ) ).Append( ": " );
        }

        private static string Quote( string value )
        {
            var quoted = new StringBuilder( "\"" );
            foreach ( var c in value ?? "" )
            {
                if ( c == '"' || c == '\\' ) quoted.Append( '\\' ).Append( c );
                else if ( c == '\n' ) quoted.Append( "\\n" );
                else if ( c < 32 ) quoted.Append( ' ' );
                else quoted.Append( c );
            }

            return quoted.Append( '"' ).ToString();
        }

        public void Open() => OpenObject( null );

        public void OpenObject( string name )
        {
            Begin( name );
            text.Append( '{' );
            closers.Push( '}' );
            first.Push( true );
        }

        public void OpenArray( string name )
        {
            Begin( name );
            text.Append( '[' );
            closers.Push( ']' );
            first.Push( true );
        }

        public void Close()
        {
            var empty = first.Pop();
            var closer = closers.Pop();
            if ( !empty ) text.Append( '\n' ).Append( '\t', closers.Count );
            text.Append( closer );
        }

        public void Value( string name, string value ) { Begin( name ); text.Append( Quote( value ) ); }

        public void Value( string name, float value ) { Begin( name ); text.Append( Num.F( value ) ); }

        public void Value( string name, int value ) { Begin( name ); text.Append( value.ToString( CultureInfo.InvariantCulture ) ); }

        public void Value( string name, bool value ) { Begin( name ); text.Append( value ? "true" : "false" ); }

        public void Strings( string name, IList<string> values )
        {
            Begin( name );
            text.Append( '[' ).Append( string.Join( ", ", values.Select( Quote ) ) ).Append( ']' );
        }

        public void Floats( string name, IList<float> values )
        {
            Begin( name );
            if ( values == null ) text.Append( "null" );
            else text.Append( '[' ).Append( string.Join( ", ", values.Select( Num.F ) ) ).Append( ']' );
        }

        public void Ints( string name, IList<int> values )
        {
            Begin( name );
            text.Append( '[' ).Append( string.Join( ", ", values.Select( v => v.ToString( CultureInfo.InvariantCulture ) ) ) ).Append( ']' );
        }

        public override string ToString() => text.ToString() + "\n";
    }
}
