using Sandbox;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// One of the avatar's toggles: what it shows and hides, and which shapes it changes, when it is not as it was prepared.
/// </summary>
public sealed class VrcAvatarToggle
{
	public string Name;
	public string Parameter;
	public bool On;
	public List<int> Shown = new List<int>();
	public List<int> Hidden = new List<int>();
	public List<int> Morphs = new List<int>();
	public List<float> Changes = new List<float>();
}

/// <summary>
/// An avatar made from a .vrcsandbox file, which BoxchatVR prepares: one model on the bones of the human body, its
/// materials and its textures. It is read a little every frame, as a script takes its time over a hundred thousand
/// vertices. Whoever wears the same avatar shares the same model, not the same materials: shapes are set on those.
/// </summary>
public sealed class VrcAvatarModel
{
	const int Magic = 0x53415642;
	const int Version = 1;
	const long MaxLength = 160L * 1024 * 1024;
	const string Shader = "shaders/vrc_avatar/vrc_toon_sandbox.shader";

	public string Name = "";
	public Model Model;
	public bool IsReady;
	public string Problem;

	/// <summary>How far it is, from 0 to 1.</summary>
	public float Progress;

	// The bones that swing: which ones, what they hang from, and where they and their ends are at rest
	public int SwingCount;
	public int[] SwingBone;
	public int[] SwingAnchor;
	public int[] SwingParent;
	public float[] SwingPull;
	public float[] SwingSpring;
	public float[] SwingGravity;
	public Vector3[] SwingPlace;
	public Rotation[] SwingTurn;
	public Vector3[] SwingTip;
	public string[] BoneNames;

	public int MorphCount;
	public int[] Visemes = new int[15];
	public int Blink = -1;
	public List<bool> Visible = new List<bool>();
	public List<VrcAvatarToggle> Toggles = new List<VrcAvatarToggle>();
	public List<Material> MorphMaterials = new List<Material>();

	/// <summary>The shapes that move something each of those materials is on.</summary>
	public List<List<int>> MorphSlots = new List<List<int>>();

	/// <summary>The bit of each group's meshes: the engine numbers groups as they come.</summary>
	public ulong[] GroupMasks = new ulong[64];
	readonly List<int> _order = new List<int>();

	byte[] _file;
	GZipStream _packed;
	MemoryStream _plain;
	BinaryReader _reader;
	long _length = 1;
	int _stage;
	int _left;
	ModelBuilder _builder;
	readonly List<Texture> _textures = new List<Texture>();
	readonly List<Material> _materials = new List<Material>();
	Texture _atlas;
	VertexAttribute[] _layout;

	// The mesh that is being read
	float[] _floats;
	byte[] _bytes;
	int _at;
	List<Vertex> _vertices;
	Material _material;
	int _group;
	BBox _bounds;

	public VrcAvatarModel( byte[] file )
	{
		_file = file;
	}

	/// <summary>Goes on reading for about this many milliseconds.</summary>
	public void Step( float milliseconds )
	{
		if ( IsReady || Problem != null ) return;

		var watch = System.Diagnostics.Stopwatch.StartNew();
		try
		{
			while ( !IsReady && Problem == null && watch.Elapsed.TotalMilliseconds < milliseconds ) Advance( watch, milliseconds );
			if ( _reader != null ) Progress = (float)_reader.BaseStream.Position / _length;
		}
		catch ( Exception e )
		{
			Problem = e.Message;
		}

		if ( IsReady || Problem != null ) Forget();
	}

	void Advance( System.Diagnostics.Stopwatch watch, float milliseconds )
	{
		if ( _stage == 0 )
		{
			if ( _packed == null ) Open();
			else if ( Unpack() ) _stage = 1;
		}
		else if ( _stage == 1 )
		{
			ReadDescription();
			_left = Count( 1024 );
			_stage = 2;
		}
		else if ( _stage == 2 )
		{
			if ( _left > 0 )
			{
				ReadTexture();
				_left--;
				return;
			}

			_left = Count( 1024 );
			_stage = 3;
		}
		else if ( _stage == 3 )
		{
			if ( _left > 0 )
			{
				ReadMaterial();
				_left--;
				return;
			}

			ReadAtlas();
			_left = Count( 1024 );
			_stage = 4;
		}
		else if ( _stage == 4 )
		{
			if ( _vertices != null && _at < _floats.Length )
			{
				ReadVertices( watch, milliseconds );
				return;
			}

			if ( _material != null )
			{
				FinishMesh();
				return;
			}

			if ( _left > 0 )
			{
				ReadMesh();
				_left--;
				return;
			}

			if ( _reader.ReadInt32() != Magic ) throw new Exception( "The avatar's file is damaged." );
			Model = _builder.Create();
			IsReady = true;
		}
	}

	void Forget()
	{
		_file = null;
		_packed = null;
		_plain = null;
		_reader = null;
		_floats = null;
		_bytes = null;
		_vertices = null;
		_builder = null;
	}

	void Open()
	{
		if ( _file == null || _file.Length < 16 || BitConverter.ToInt32( _file, 0 ) != Magic ) throw new Exception( "This is not an avatar prepared for Sandbox." );
		if ( BitConverter.ToInt32( _file, 4 ) != Version ) throw new Exception( "This avatar was prepared for another version of the addon: update it, or prepare the avatar again in BoxchatVR." );

		var packed = new MemoryStream( _file );
		packed.Position = 8;
		_packed = new GZipStream( packed, CompressionMode.Decompress );
		_plain = new MemoryStream();
		_bytes = new byte[512 * 1024];
		_file = null;
	}

	/// <summary>Unpacks one more piece. True at the end.</summary>
	bool Unpack()
	{
		var read = _packed.Read( _bytes, 0, _bytes.Length );
		if ( read > 0 )
		{
			// A small file can say it is a huge one
			_plain.Write( _bytes, 0, read );
			if ( _plain.Length > MaxLength ) throw new Exception( "The avatar is too large." );
			return false;
		}

		_plain.Position = 0;
		_length = _plain.Length;
		_reader = new BinaryReader( _plain );
		_packed = null;
		_plain = null;
		return true;
	}

	int Count( int most )
	{
		var count = _reader.ReadInt32();
		if ( count < 0 || count > most ) throw new Exception( "The avatar's file is damaged." );
		return count;
	}

	Vector3 ReadVector()
	{
		var x = _reader.ReadSingle();
		var y = _reader.ReadSingle();
		var z = _reader.ReadSingle();
		return new Vector3( x, y, z );
	}

	void ReadDescription()
	{
		Name = _reader.ReadString();
		_builder = Model.Builder.WithName( "vrc_avatar" );

		var bones = Count( 256 );
		BoneNames = new string[bones];
		var places = new Vector3[bones];
		var turns = new Rotation[bones];
		var rest = new Transform[bones];
		for ( var i = 0; i < bones; i++ )
		{
			BoneNames[i] = _reader.ReadString();
			var parent = _reader.ReadInt32();
			if ( parent >= i ) throw new Exception( "The avatar's file is damaged." );
			places[i] = ReadVector();
			var x = _reader.ReadSingle();
			var y = _reader.ReadSingle();
			var z = _reader.ReadSingle();
			var w = _reader.ReadSingle();
			turns[i] = new Rotation( x, y, z, w );

			// The builder takes where a bone is in the model, whatever it says of its parent
			var local = new Transform( places[i], turns[i] );
			rest[i] = parent < 0 ? local : rest[parent].ToWorld( local );
			_builder.AddBone( BoneNames[i], rest[i].Position, rest[i].Rotation, parent < 0 ? null : BoneNames[parent] );
		}

		SwingCount = Count( 256 );
		SwingBone = new int[SwingCount];
		SwingAnchor = new int[SwingCount];
		SwingParent = new int[SwingCount];
		SwingPull = new float[SwingCount];
		SwingSpring = new float[SwingCount];
		SwingGravity = new float[SwingCount];
		SwingPlace = new Vector3[SwingCount];
		SwingTurn = new Rotation[SwingCount];
		SwingTip = new Vector3[SwingCount];
		for ( var i = 0; i < SwingCount; i++ )
		{
			SwingBone[i] = Count( bones - 1 );
			SwingAnchor[i] = Count( bones - 1 );
			SwingParent[i] = _reader.ReadInt32();
			if ( SwingParent[i] >= i ) throw new Exception( "The avatar's file is damaged." );
			SwingPull[i] = _reader.ReadSingle();
			SwingSpring[i] = _reader.ReadSingle();
			SwingGravity[i] = _reader.ReadSingle();
			SwingTip[i] = ReadVector();
			SwingPlace[i] = places[SwingBone[i]];
			SwingTurn[i] = turns[SwingBone[i]];
		}

		MorphCount = Count( 1024 );
		for ( var i = 0; i < 15; i++ ) Visemes[i] = _reader.ReadInt32();
		Blink = _reader.ReadInt32();

		var groups = Count( 64 );
		for ( var i = 0; i < groups; i++ ) Visible.Add( _reader.ReadBoolean() );

		var toggles = Count( 256 );
		for ( var i = 0; i < toggles; i++ )
		{
			var toggle = new VrcAvatarToggle();
			toggle.Name = _reader.ReadString();
			toggle.Parameter = _reader.ReadString();
			toggle.On = _reader.ReadBoolean();
			var changed = Count( 4096 );
			for ( var c = 0; c < changed; c++ )
			{
				var mesh = _reader.ReadInt32();
				if ( _reader.ReadBoolean() ) toggle.Shown.Add( mesh );
				else toggle.Hidden.Add( mesh );
			}

			var morphs = Count( 1024 );
			for ( var m = 0; m < morphs; m++ )
			{
				toggle.Morphs.Add( _reader.ReadInt32() );
				toggle.Changes.Add( _reader.ReadSingle() );
			}

			Toggles.Add( toggle );
		}
	}

	void ReadTexture()
	{
		var width = Count( 4096 );
		var height = Count( 4096 );
		var mips = Count( 16 );
		var packed = _reader.ReadBoolean();
		var data = _reader.ReadBytes( Count( 64 * 1024 * 1024 ) );

		// The engine trusts what it is given: the pixels are all there, or there is no texture
		var expected = 0;
		for ( var mip = 0; mip < mips; mip++ )
		{
			var w = Math.Max( 1, width >> mip );
			var h = Math.Max( 1, height >> mip );
			expected += packed ? (w + 3) / 4 * ((h + 3) / 4) * 16 : w * h * 4;
		}

		if ( width < 1 || height < 1 || mips < 1 || data.Length != expected ) throw new Exception( "The avatar's file is damaged." );
		_textures.Add( Texture.Create( width, height, packed ? ImageFormat.BC7 : ImageFormat.RGBA8888 ).WithData( data, data.Length ).WithMips( mips ).WithStaticUsage().Finish() );
	}

	void ReadMaterial()
	{
		var material = Material.Create( "vrc_avatar_" + _materials.Count, Shader );
		var entries = Count( 4096 );
		for ( var i = 0; i < entries; i++ )
		{
			var kind = _reader.ReadInt32();
			var key = _reader.ReadString();
			if ( kind == 5 )
			{
				material.Set( key, _textures[_reader.ReadInt32()] );
				continue;
			}

			var x = _reader.ReadSingle();
			if ( kind == 0 ) material.SetFeature( key, (int)x );
			else if ( kind == 1 ) material.Set( key, x );
			else if ( kind == 2 ) material.Set( key, (int)x );
			else if ( kind == 3 ) material.Set( key, x != 0f );
			else
			{
				var y = _reader.ReadSingle();
				var z = _reader.ReadSingle();
				var w = _reader.ReadSingle();
				material.Set( key, new Vector4( x, y, z, w ) );
			}
		}

		_materials.Add( material );
	}

	void ReadAtlas()
	{
		var width = Count( 4096 );
		var height = Count( 16384 );
		var data = _reader.ReadBytes( width * height * 8 );
		if ( width < 1 || height < 1 || data.Length != width * height * 8 ) throw new Exception( "The avatar's file is damaged." );
		_atlas = Texture.Create( width, height, ImageFormat.RGBA16161616F ).WithData( data, data.Length ).Finish();

		_layout = new VertexAttribute[]
		{
			new VertexAttribute( VertexAttributeType.Position, VertexAttributeFormat.Float32, 3 ),
			new VertexAttribute( VertexAttributeType.BlendIndices, VertexAttributeFormat.UInt8, 4 ),
			new VertexAttribute( VertexAttributeType.Normal, VertexAttributeFormat.Float32, 3 ),
			new VertexAttribute( VertexAttributeType.TexCoord, VertexAttributeFormat.Float32, 2, 0 ),
			new VertexAttribute( VertexAttributeType.TexCoord, VertexAttributeFormat.Float32, 2, 1 ),
			new VertexAttribute( VertexAttributeType.TexCoord, VertexAttributeFormat.Float32, 2, 2 ),
			new VertexAttribute( VertexAttributeType.Color, VertexAttributeFormat.UInt8, 4 ),
			new VertexAttribute( VertexAttributeType.BlendWeights, VertexAttributeFormat.UInt8, 4 ),
			new VertexAttribute( VertexAttributeType.Tangent, VertexAttributeFormat.Float32, 4 ),
		};
	}

	void ReadMesh()
	{
		_material = _materials[_reader.ReadInt32()];
		_group = _reader.ReadInt32();
		if ( _group >= Visible.Count ) throw new Exception( "The avatar's file is damaged." );
		var least = ReadVector();
		var most = ReadVector();
		_bounds = new BBox( least, most );
		var morphs = Count( 1024 );
		if ( morphs > 0 )
		{
			var known = MorphMaterials.IndexOf( _material );
			if ( known < 0 )
			{
				known = MorphMaterials.Count;
				MorphMaterials.Add( _material );
				MorphSlots.Add( new List<int>() );
				_material.Set( "g_tMorphAtlas", _atlas );
				_material.Set( "g_nMorphCount", MorphCount );
			}

			for ( var i = 0; i < morphs; i++ )
			{
				var slot = _reader.ReadInt32();
				if ( !MorphSlots[known].Contains( slot ) ) MorphSlots[known].Add( slot );
			}
		}

		// None of its own: an outline is the mesh before, turned over
		var count = Count( 4000000 );
		if ( count == 0 ) return;

		_bytes = _reader.ReadBytes( count * 76 );
		if ( _bytes.Length != count * 76 ) throw new Exception( "The avatar's file is damaged." );
		_floats = new float[count * 19];
		Buffer.BlockCopy( _bytes, 0, _floats, 0, _bytes.Length );
		_vertices = new List<Vertex>( count );
		_at = 0;
	}

	/// <summary>
	/// The engine's own Vertex is the one type of that size a script can fill. What its fields hold is what the layout says,
	/// not what they are called.
	/// </summary>
	void ReadVertices( System.Diagnostics.Stopwatch watch, float milliseconds )
	{
		var f = _floats;
		var b = _bytes;
		var list = _vertices;
		var v = new Vertex();
		var i = _at;
		while ( i < f.Length )
		{
			var end = Math.Min( f.Length, i + 19 * 64 );
			for ( ; i < end; i += 19 )
			{
				v.Position = new Vector3( f[i], f[i + 1], f[i + 2] );
				v.Color = new Color32( b[i * 4 + 12], b[i * 4 + 13], b[i * 4 + 14], b[i * 4 + 15] );
				v.Normal = new Vector3( f[i + 4], f[i + 5], f[i + 6] );
				v.TexCoord0 = new Vector4( f[i + 7], f[i + 8], f[i + 9], f[i + 10] );
				v.TexCoord1 = new Vector4( f[i + 11], f[i + 12], f[i + 13], f[i + 14] );
				v.Tangent = new Vector4( f[i + 15], f[i + 16], f[i + 17], f[i + 18] );
				list.Add( v );
			}

			if ( watch.Elapsed.TotalMilliseconds > milliseconds ) break;
		}

		// No vertex may follow a bone there is not
		var bones = BoneNames.Length;
		for ( var at = _at * 4 + 12; at < i * 4; at += 76 )
		{
			if ( b[at] >= bones || b[at + 1] >= bones || b[at + 2] >= bones || b[at + 3] >= bones ) throw new Exception( "The avatar's file is damaged." );
		}

		_at = i;
	}

	void FinishMesh()
	{
		var count = Count( 12000000 );
		var bytes = _reader.ReadBytes( count * 4 );
		var indices = new int[count];
		Buffer.BlockCopy( bytes, 0, indices, 0, bytes.Length );
		if ( _vertices == null || bytes.Length != count * 4 || count == 0 || count % 3 != 0 || indices.Max() >= _vertices.Count || indices.Min() < 0 ) throw new Exception( "The avatar's file is damaged." );

		var mesh = new Mesh( _material );
		mesh.CreateVertexBuffer<Vertex>( _vertices.Count, _layout, _vertices );
		mesh.CreateIndexBuffer( count, new List<int>( indices ) );
		mesh.Bounds = _bounds;
		if ( _group >= 0 && !_order.Contains( _group ) )
		{
			GroupMasks[_group] = 1ul << _order.Count;
			_order.Add( _group );
		}

		if ( _group >= 0 ) _builder.AddMesh( mesh, "r" + _group, 0 );
		else _builder.AddMesh( mesh );
		_material = null;
	}

	/// <summary>Frees the textures. Nobody may wear it any more.</summary>
	public void Dispose()
	{
		foreach ( var texture in _textures ) texture.Dispose();
		if ( _atlas != null ) _atlas.Dispose();
		_textures.Clear();
		Problem = "gone";
		IsReady = false;
	}
}
