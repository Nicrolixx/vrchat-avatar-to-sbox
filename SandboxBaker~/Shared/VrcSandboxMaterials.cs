using System.IO;

/// <summary>
/// The materials and textures of an avatar <see cref="VrcSandboxBaker"/> bakes: those its parts show now, with what its
/// animations changed on them, and textures small enough to go from one player to the others through the game.
/// </summary>
internal sealed class VrcSandboxMaterials
{
	/// <summary>What the textures should weigh at most, together.</summary>
	const long WantedBytes = 24L * 1024 * 1024;

	/// <summary>
	/// Textures grow in this order, those that are seen the most first, as long as there is room: the avatar's colours,
	/// then the others.
	/// </summary>
	static readonly (int Size, bool Colours)[] Steps = [(512, true), (256, false), (1024, true), (512, false), (2048, true), (1024, false)];

	/// <summary>A material, as one slot of one mesh shows it when it has its own.</summary>
	readonly record struct Shown( int Material, int Renderer, int Slot, bool Outline );

	readonly VrcAvatarBundle _bundle;
	readonly VrcAvatarInfo _info;
	readonly VrcAvatarState _state;
	readonly Dictionary<Shown, int> _numbers = new();
	readonly List<List<VrcAvatarBundle.Entry>> _materials = new();

	/// <summary>How many vertices each material is worn by now: what textures are seen the most.</summary>
	readonly List<int> _seen = new();

	public VrcSandboxMaterials( VrcAvatarBundle bundle, VrcAvatarInfo info, VrcAvatarState state )
	{
		_bundle = bundle;
		_info = info;
		_state = state;
	}

	bool HasOwn( VrcAvatarBundle.PartData part ) => part.Renderer >= 0 && part.Renderer < _info.Renderers.Count && _info.Renderers[part.Renderer].OwnMaterials;

	/// <summary>The avatar's material a part shows now: an animation may have put another in its slot.</summary>
	int Worn( VrcAvatarBundle.PartData part )
	{
		if ( !HasOwn( part ) || part.Slot < 0 || part.Slot >= _state.Slots[part.Renderer].Length ) return part.Material;

		var worn = _state.Slots[part.Renderer][part.Slot];
		return worn >= 0 && worn < _bundle.Materials.Length ? worn : part.Material;
	}

	public bool Outlined( VrcAvatarBundle.PartData part ) => VrcAvatarBuilder.HasFeature( _bundle.Materials[Worn( part )], "F_OUTLINE" );
	public bool InsideOut( VrcAvatarBundle.PartData part ) => VrcAvatarBuilder.HasFeature( _bundle.Materials[Worn( part )], "F_INSIDE_OUT" );

	/// <summary>The number, in the file, of the material a part or its outline is drawn with.</summary>
	public int Of( VrcAvatarBundle.PartData part, bool outline )
	{
		var worn = Worn( part );
		var key = HasOwn( part ) ? new Shown( worn, part.Renderer, part.Slot, outline ) : new Shown( worn, -1, -1, outline );
		var seen = outline || !_state.IsVisible( part.Renderer ) ? 0 : part.Vertices.Length;
		if ( _numbers.TryGetValue( key, out var number ) )
		{
			_seen[number] += seen;
			return number;
		}

		var changes = new Dictionary<string, Vector4>();
		if ( HasOwn( part ) )
		{
			foreach ( var (name, value) in _state.MaterialValues[part.Renderer] ?? new() ) changes[name] = value;
			foreach ( var (name, value) in _state.SlotValues[part.Renderer] ?? new() )
			{
				if ( name.Material == worn ) changes[name.Key] = value;
			}
		}

		_materials.Add( VrcAvatarBuilder.Resolve( _bundle.Materials[worn], changes, outline ) );
		_seen.Add( seen );
		return _numbers[key] = _materials.Count - 1;
	}

	public void Write( BinaryWriter w )
	{
		// The textures they use. The colours that stand in for missing ones become one pixel
		var textures = new List<VrcAvatarBundle.TextureData>();
		var colours = new HashSet<int>();
		var numbers = new Dictionary<int, int>();
		var plain = new Dictionary<Color32, int>();

		int Number( VrcAvatarBundle.Entry entry )
		{
			if ( entry.Texture < 0 ) return Plain( entry.Value );

			if ( !numbers.TryGetValue( entry.Texture, out var number ) )
			{
				number = numbers[entry.Texture] = textures.Count;
				textures.Add( _bundle.Textures[entry.Texture] );
			}

			if ( entry.Key is "g_tColorMap" or "ColorMap" or "g_tColor" ) colours.Add( number );
			return number;
		}

		int Plain( Vector4 colour )
		{
			static byte Byte( float x ) => (byte)(x.Clamp( 0f, 1f ) * 255f + 0.5f);
			var pixel = new Color32( Byte( colour.x ), Byte( colour.y ), Byte( colour.z ), Byte( colour.w ) );
			if ( plain.TryGetValue( pixel, out var number ) ) return number;

			textures.Add( new VrcAvatarBundle.TextureData { Width = 1, Height = 1, Mips = 1, Format = ImageFormat.RGBA8888, Data = [pixel.r, pixel.g, pixel.b, pixel.a] } );
			return plain[pixel] = textures.Count - 1;
		}

		var resolved = _materials.Select( x => x.Select( y => (Entry: y, Texture: y.Kind == VrcAvatarBundle.EntryKind.Texture ? Number( y ) : -1) ).ToList() ).ToList();

		// As large as they can be together, what is seen the most before the rest
		var uses = new int[textures.Count];
		for ( var m = 0; m < resolved.Count; m++ )
		{
			foreach ( var texture in resolved[m].Where( x => x.Texture >= 0 ).Select( x => x.Texture ).Distinct() ) uses[texture] += _seen[m];
		}

		var skips = textures.Select( ( x, i ) => Skip( x, colours.Contains( i ) ? 256 : 128 ) ).ToArray();
		var total = textures.Select( ( x, i ) => Size( x, skips[i] ) ).Sum();
		foreach ( var (wanted, isColour) in Steps )
		{
			foreach ( var i in Enumerable.Range( 0, textures.Count ).Where( x => colours.Contains( x ) == isColour ).OrderByDescending( x => uses[x] ) )
			{
				var skip = Skip( textures[i], wanted );
				var more = Size( textures[i], skip ) - Size( textures[i], skips[i] );
				if ( skip >= skips[i] || total + more > WantedBytes ) continue;

				skips[i] = skip;
				total += more;
			}
		}

		w.Write( textures.Count );
		for ( var i = 0; i < textures.Count; i++ )
		{
			var texture = textures[i];
			var skip = skips[i];
			var size = (int)Size( texture, skip );
			w.Write( Math.Max( 1, texture.Width >> skip ) );
			w.Write( Math.Max( 1, texture.Height >> skip ) );
			w.Write( texture.Mips - skip );
			w.Write( texture.Format == ImageFormat.BC7 );
			w.Write( size );

			// The smallest mip is first: the ones left out are at the end
			w.Write( texture.Data, 0, size );
		}

		w.Write( resolved.Count );
		foreach ( var material in resolved )
		{
			w.Write( material.Count );
			foreach ( var (entry, texture) in material )
			{
				w.Write( (int)entry.Kind );
				w.Write( entry.Key );
				if ( entry.Kind == VrcAvatarBundle.EntryKind.Texture )
				{
					w.Write( texture );
					continue;
				}

				w.Write( entry.Value.x );
				if ( entry.Kind != VrcAvatarBundle.EntryKind.Vector ) continue;

				w.Write( entry.Value.y );
				w.Write( entry.Value.z );
				w.Write( entry.Value.w );
			}
		}
	}

	/// <summary>How many of the largest mips go for a texture to be no larger than this, its blocks staying whole.</summary>
	static int Skip( VrcAvatarBundle.TextureData texture, int size )
	{
		var skip = 0;
		while ( skip + 1 < texture.Mips && Math.Max( texture.Width, texture.Height ) >> skip > size
			&& (texture.Width >> (skip + 1)) % 4 == 0 && (texture.Height >> (skip + 1)) % 4 == 0 ) skip++;

		return skip;
	}

	static long Size( VrcAvatarBundle.TextureData texture, int skip )
	{
		long size = texture.Data.Length;
		for ( var mip = 0; mip < skip; mip++ )
		{
			var width = Math.Max( 1, texture.Width >> mip );
			var height = Math.Max( 1, texture.Height >> mip );
			size -= texture.Format == ImageFormat.BC7 ? (long)((width + 3) / 4) * ((height + 3) / 4) * 16 : (long)width * height * 4;
		}

		return size;
	}
}
