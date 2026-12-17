using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VRChatToSbox.Tests
{
    /// <summary>A little robot with a humanoid rig, a skinned body, a menu and the VRChat descriptor, made on the spot.</summary>
    public static class TestAvatar
    {
        private static readonly (HumanBodyBones Bone, HumanBodyBones Parent, Vector3 At)[] Skeleton =
        {
            (HumanBodyBones.Hips, HumanBodyBones.LastBone, new Vector3( 0, 1f, 0 )),
            (HumanBodyBones.Spine, HumanBodyBones.Hips, new Vector3( 0, 1.1f, 0 )),
            (HumanBodyBones.Chest, HumanBodyBones.Spine, new Vector3( 0, 1.25f, 0 )),
            (HumanBodyBones.Neck, HumanBodyBones.Chest, new Vector3( 0, 1.5f, 0 )),
            (HumanBodyBones.Head, HumanBodyBones.Neck, new Vector3( 0, 1.6f, 0 )),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.Hips, new Vector3( -0.1f, 0.95f, 0 )),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, new Vector3( -0.1f, 0.5f, 0.01f )),
            (HumanBodyBones.LeftFoot, HumanBodyBones.LeftLowerLeg, new Vector3( -0.1f, 0.08f, 0 )),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips, new Vector3( 0.1f, 0.95f, 0 )),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, new Vector3( 0.1f, 0.5f, 0.01f )),
            (HumanBodyBones.RightFoot, HumanBodyBones.RightLowerLeg, new Vector3( 0.1f, 0.08f, 0 )),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.Chest, new Vector3( -0.2f, 1.42f, 0 )),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftUpperArm, new Vector3( -0.45f, 1.42f, 0 )),
            (HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm, new Vector3( -0.7f, 1.42f, 0 )),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.Chest, new Vector3( 0.2f, 1.42f, 0 )),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, new Vector3( 0.45f, 1.42f, 0 )),
            (HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm, new Vector3( 0.7f, 1.42f, 0 )),
        };

        public static void MakeScene( string path )
        {
            AssetDatabase.DeleteAsset( "Assets/Test" );
            AssetDatabase.CreateFolder( "Assets", "Test" );
            var scene = EditorSceneManager.NewScene( NewSceneSetup.DefaultGameObjects );
            var robin = Make( "Robin" );
            var other = UnityEngine.Object.Instantiate( robin );
            other.name = "Robin summer";
            other.SetActive( false );
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene( scene, path );
        }

        private static Material Coloured( string name, Color colour, string shader = "Standard" )
        {
            var texture = new Texture2D( 1024, 1024, TextureFormat.RGB24, true );
            var pixels = new Color32[1024 * 1024];
            var random = new System.Random( name.Length );
            for ( var i = 0; i < pixels.Length; i++ ) pixels[i] = (Color32)( colour * (float)( 0.92 + random.NextDouble() * 0.08 ) );
            texture.SetPixels32( pixels );
            var file = "Assets/Test/" + name + ".png";
            File.WriteAllBytes( file, texture.EncodeToPNG() );
            AssetDatabase.ImportAsset( file );
            var material = new Material( Shader.Find( shader ) ) { name = name, mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>( file ) };
            AssetDatabase.CreateAsset( material, "Assets/Test/" + name + ".mat" );
            return material;
        }

        private static GameObject Make( string name )
        {
            var root = new GameObject( name );
            var bones = new Dictionary<HumanBodyBones, Transform>();
            foreach ( var (bone, parent, at) in Skeleton )
            {
                var t = new GameObject( bone.ToString() ).transform;
                t.SetParent( parent == HumanBodyBones.LastBone ? root.transform : bones[parent], false );
                t.position = at;
                bones[bone] = t;
            }

            var human = new HumanDescription
            {
                human = Skeleton.Select( s => new HumanBone { boneName = s.Bone.ToString(), humanName = HumanTrait.BoneName[(int)s.Bone], limit = new HumanLimit { useDefaultValues = true } } ).ToArray(),
                skeleton = root.GetComponentsInChildren<Transform>().Select( t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = Vector3.one } ).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f,
            };
            var rig = AvatarBuilder.BuildHumanAvatar( root, human );
            rig.name = "Rig";
            AssetDatabase.CreateAsset( rig, "Assets/Test/Rig.asset" );
            root.AddComponent<Animator>().avatar = rig;

            Body( root, bones, "Body", Coloured( "Metal", new Color( 0.75f, 0.78f, 0.85f ) ), 1f, true );
            Body( root, bones, "Jacket", Coloured( "Fabric", new Color( 0.25f, 0.45f, 0.8f ) ), 1.25f, false );
            var hat = GameObject.CreatePrimitive( PrimitiveType.Sphere );
            UnityEngine.Object.DestroyImmediate( hat.GetComponent<Collider>() );
            hat.name = "Hat";
            hat.transform.SetParent( bones[HumanBodyBones.Head], false );
            hat.transform.localPosition = new Vector3( 0, 0.22f, 0 );
            hat.transform.localScale = new Vector3( 0.3f, 0.12f, 0.3f );
            hat.GetComponent<MeshRenderer>().sharedMaterial = Coloured( "Felt", new Color( 0.85f, 0.3f, 0.25f ), "Unlit/Texture" );

            Descriptor( root );
            return root;
        }

        // Boxes along the bones, each following its own
        private static void Body( GameObject root, Dictionary<HumanBodyBones, Transform> bones, string name, Material material, float fat, bool whole )
        {
            var cube = Resources.GetBuiltinResource<Mesh>( "Cube.fbx" );
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var triangles = new List<int>();
            var list = Skeleton.Select( s => bones[s.Bone] ).ToArray();
            var head = 0;
            for ( var i = 0; i < Skeleton.Length; i++ )
            {
                var bone = Skeleton[i].Bone;
                var clothed = bone == HumanBodyBones.Chest || bone == HumanBodyBones.Spine || bone.ToString().EndsWith( "Arm" );
                if ( !whole && !clothed ) continue;
                var from = Skeleton[i].At;
                var child = Skeleton.FirstOrDefault( s => s.Parent == bone && bone != HumanBodyBones.Hips );
                var to = child.At != Vector3.zero ? child.At : bone == HumanBodyBones.Head ? from + Vector3.up * 0.25f : bone.ToString().EndsWith( "Foot" ) ? from + new Vector3( 0, -0.05f, 0.15f ) : from + ( from - Skeleton.First( s => s.Bone == Skeleton[i].Parent || Skeleton[i].Parent == HumanBodyBones.LastBone ).At ).normalized * 0.12f;
                if ( bone == HumanBodyBones.Chest ) to = from + Vector3.up * 0.22f;
                var along = to - from;
                var size = bone == HumanBodyBones.Head ? 0.24f : bone == HumanBodyBones.Chest || bone == HumanBodyBones.Spine || bone == HumanBodyBones.Hips ? 0.28f : 0.09f;
                var turn = along.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation( Vector3.up, along.normalized ) : Quaternion.identity;
                if ( bone == HumanBodyBones.Head ) head = vertices.Count;
                var start = vertices.Count;
                foreach ( var v in cube.vertices ) vertices.Add( ( from + to ) / 2 + turn * Vector3.Scale( v, new Vector3( size * fat, Mathf.Max( along.magnitude, 0.12f ), size * 0.7f * fat ) ) );
                foreach ( var n in cube.normals ) normals.Add( turn * n );
                uvs.AddRange( cube.uv );
                for ( var v = 0; v < cube.vertexCount; v++ ) weights.Add( new BoneWeight { boneIndex0 = i, weight0 = 1f } );
                triangles.AddRange( cube.triangles.Select( t => t + start ) );
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices( vertices );
            mesh.SetNormals( normals );
            mesh.SetUVs( 0, uvs );
            mesh.SetTriangles( triangles, 0 );
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = list.Select( b => b.worldToLocalMatrix ).ToArray();
            mesh.RecalculateTangents();
            if ( whole )
            {
                var delta = new Vector3[mesh.vertexCount];
                for ( var i = head; i < head + 24; i++ ) delta[i] = Vector3.forward * 0.02f;
                mesh.AddBlendShapeFrame( "vrc.v_aa", 100f, delta, null, null );
            }

            AssetDatabase.CreateAsset( mesh, "Assets/Test/" + name + ".asset" );
            var part = new GameObject( name );
            part.transform.SetParent( root.transform, false );
            var renderer = part.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.bones = list;
            renderer.rootBone = bones[HumanBodyBones.Hips];
            renderer.sharedMaterial = material;
        }

        private static Type Sdk( string name ) => AppDomain.CurrentDomain.GetAssemblies().Select( a => a.GetType( name ) ).FirstOrDefault( t => t != null );

        private static void Descriptor( GameObject root )
        {
            var type = Sdk( "VRC.SDK3.Avatars.Components.VRCAvatarDescriptor" );
            if ( type == null ) return;
            var descriptor = root.AddComponent( type );
            type.GetField( "ViewPosition" ).SetValue( descriptor, new Vector3( 0, 1.7f, 0.12f ) );
            var clothes = Menu( "Clothes", ("Jacket", "Toggle", null), ("Hat", "Toggle", null) );
            var adult = Menu( "Adult", ("Something", "Toggle", null) );
            var main = Menu( "Main", ("Clothes", "SubMenu", clothes), ("Colour", "RadialPuppet", null), ("Dance", "Button", null), ("NSFW", "SubMenu", adult) );
            type.GetField( "expressionsMenu" ).SetValue( descriptor, main );
            type.GetField( "customExpressions" ).SetValue( descriptor, true );
        }

        private static ScriptableObject Menu( string name, params (string Name, string Type, ScriptableObject Sub)[] entries )
        {
            var type = Sdk( "VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu" );
            var menu = ScriptableObject.CreateInstance( type );
            var control = type.GetNestedType( "Control" );
            var list = (System.Collections.IList)type.GetField( "controls" ).GetValue( menu );
            foreach ( var entry in entries )
            {
                var one = Activator.CreateInstance( control );
                control.GetField( "name" ).SetValue( one, entry.Name );
                control.GetField( "type" ).SetValue( one, Enum.Parse( control.GetNestedType( "ControlType" ), entry.Type ) );
                control.GetField( "subMenu" ).SetValue( one, entry.Sub );
                list.Add( one );
            }

            AssetDatabase.CreateAsset( menu, "Assets/Test/Menu " + name + ".asset" );
            return menu;
        }

        /// <summary>Everything the window warns about at once. The scene is not saved.</summary>
        public static void Break( GameObject avatar )
        {
            var descriptor = avatar.GetComponents<Component>().FirstOrDefault( c => c != null && c.GetType().Name == "VRCAvatarDescriptor" );
            descriptor?.GetType().GetField( "ViewPosition" ).SetValue( descriptor, Vector3.zero );
            foreach ( var name in new[] { "Glove", "Boot" } )
            {
                var lost = new GameObject( name );
                lost.transform.SetParent( avatar.transform );
                lost.AddComponent<SkinnedMeshRenderer>();
            }

            var bare = GameObject.CreatePrimitive( PrimitiveType.Cube );
            bare.transform.SetParent( avatar.transform );
            bare.transform.localScale = Vector3.one * 0.1f;
            bare.GetComponent<MeshRenderer>().sharedMaterials = new Material[0];
        }
    }
}
