// What else the avatar's code names of the engine. The human body is real; textures, materials and models are only there
// for the code that builds an avatar in a game to compile: nothing here calls it.

namespace Sandbox
{
	[AttributeUsage( AttributeTargets.Property )]
	public sealed class PropertyAttribute : Attribute;

	[AttributeUsage( AttributeTargets.Class )]
	public sealed class AssetTypeAttribute : Attribute
	{
		public string Name { get; set; }
		public string Extension { get; set; }
		public string Category { get; set; }
	}

	public static class VertexLayout
	{
		public sealed class PositionAttribute : Attribute;
		public sealed class NormalAttribute : Attribute;
		public sealed class TangentAttribute : Attribute;
		public sealed class ColorAttribute : Attribute;
		public sealed class BlendIndicesAttribute : Attribute;
		public sealed class BlendWeightAttribute : Attribute;

		public sealed class TexCoordAttribute : Attribute
		{
			public TexCoordAttribute( int index = 0 )
			{
			}
		}
	}

	public enum ImageFormat
	{
		RGBA8888,
		BC7,
	}

	public readonly struct MorphDelta
	{
		public readonly int VertexIndex;
		public readonly Vector3 PositionDelta;
		public readonly Vector3 NormalDelta;

		public MorphDelta( int vertexIndex, Vector3 positionDelta, Vector3 normalDelta )
		{
			VertexIndex = vertexIndex;
			PositionDelta = positionDelta;
			NormalDelta = normalDelta;
		}
	}

	/// <summary>The bones of a model, with where they are in it at rest.</summary>
	public sealed class BoneCollection
	{
		public sealed class Bone
		{
			public string Name;
			public int Index;
			public Bone Parent;
			public Transform LocalTransform;
		}

		public IReadOnlyList<Bone> AllBones;
		public Bone GetBone( string name ) => AllBones.FirstOrDefault( x => string.Equals( x.Name, name, StringComparison.OrdinalIgnoreCase ) );
	}

	public static class Log
	{
		public static readonly List<string> Lines = new();
		public static void Info( object message ) => Lines.Add( message?.ToString() ?? "" );
		public static void Warning( object message ) => Info( message );
		public static void Warning( Exception e, object message ) => Info( message );
	}

	public static class Extensions
	{
		public static string Truncate( this string text, int most ) => text is null || text.Length <= most ? text : text.Substring( 0, most );
		public static bool IsValid( this Model model ) => model is not null;
	}

	public static class Game
	{
		/// <summary>The same numbers each time: an avatar prepared twice is the same file.</summary>
		public static readonly Dice Random = new();

		public sealed class Dice
		{
			readonly Random _random = new( 1 );
			public float Float( float min = 0f, float max = 1f ) => min + (max - min) * (float)_random.NextDouble();
			public int Int( int min, int max ) => _random.Next( min, max + 1 );
		}
	}

	public static class GameTask
	{
		public static Task Yield() => Task.CompletedTask;
	}

	// ----------------------------------------------------------------------------------------------------------------
	// Nothing below does anything

	public class GameResource
	{
		public string ResourcePath { get; set; }

		protected virtual Bitmap CreateAssetTypeIcon( int width, int height ) => null;
		protected static Bitmap CreateSimpleAssetTypeIcon( string icon, int width, int height, string color ) => null;
	}

	public sealed class Bitmap;

	public sealed class Texture : IDisposable
	{
		public static TextureBuilder Create( int width, int height, ImageFormat format = ImageFormat.RGBA8888 ) => throw new NotSupportedException();
		public void Dispose()
		{
		}
	}

	public sealed class TextureBuilder
	{
		public TextureBuilder WithData( byte[] data, int size = 0 ) => this;
		public TextureBuilder WithMips( int mips ) => this;
		public TextureBuilder WithStaticUsage() => this;
		public Texture Finish() => null;
	}

	public sealed class Attributes
	{
		public void Set( string name, int value )
		{
		}
	}

	public sealed class Material
	{
		public Attributes Attributes => null;
		public static Material Create( string name, string shader ) => throw new NotSupportedException();
		public Material CreateCopy( string name = null ) => null;
		public void Set( string name, float value )
		{
		}

		public void Set( string name, int value )
		{
		}

		public void Set( string name, bool value )
		{
		}

		public void Set( string name, Vector4 value )
		{
		}

		public void Set( string name, Texture value )
		{
		}

		public void SetFeature( string name, int value )
		{
		}
	}

	public sealed class Mesh
	{
		public BBox Bounds;

		public Mesh( Material material )
		{
		}

		public void CreateVertexBuffer<T>( int count, Span<T> data )
		{
		}

		public void CreateIndexBuffer( int count, Span<int> data )
		{
		}

		public void AddMorph( string name, MorphDelta[] deltas )
		{
		}
	}

	public sealed class SceneModel
	{
		public ulong MeshGroupMask;
		public Model Model;
		public MorphWeights Morphs;

		public void SetMaterialOverride( Material material, string attribute, int value )
		{
		}
	}

	public sealed class MorphWeights
	{
		public void Set( int index, float weight, float fade )
		{
		}
	}

	public sealed class MorphNames
	{
		public string[] Names;
	}

	public sealed class ModelParts
	{
		public sealed class Part
		{
			public string Name;
			public List<Choice> Choices;
		}

		public sealed class Choice
		{
			public ulong Mask;
		}

		public List<Part> All;
	}

	public sealed class ModelBuilder
	{
		public ModelBuilder WithName( string name ) => this;

		public void AddBone( string name, Vector3 position, Rotation rotation, string parent )
		{
		}

		public void AddMesh( Mesh mesh )
		{
		}

		public void AddMesh( Mesh mesh, string group, int choice )
		{
		}

		public Model Create() => null;
	}

	public sealed partial class Model
	{
		public static ModelBuilder Builder => throw new NotSupportedException();
		public bool IsError => false;
		public int MorphCount => 0;
		public MorphNames Morphs;
		public ModelParts Parts;
	}
}
