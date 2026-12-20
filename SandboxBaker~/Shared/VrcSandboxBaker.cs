using System.IO;
using System.IO.Compression;

/// <summary>
/// Makes of an avatar what the "VRChat Avatars" addon wears in the normal Sandbox, where BoxchatVR's code is not.
///
/// An addon there is a script: it has no time to pose a thousand bones. So the avatar is fitted once and for all onto the
/// skeleton of s&amp;box's human body, and the engine then moves it as it moves clothes. What the avatar shows right now
/// is baked in; its menu's toggles are played here one by one, and the addon is only told what each one changes.
///
/// docs/architecture/sandbox-addon.md describes the file. Nothing in it is encrypted.
/// </summary>
internal static class VrcSandboxBaker
{
	public const int Magic = 0x53415642; // BVAS
	public const int Version = 1;

	const int MaxSwinging = 48;
	const int MaxToggles = 64;
	const int MaxMorphs = 256;

	/// <summary>What toggles show and hide is switched by group, and the engine has 64 of those.</summary>
	const int MaxGroups = 60;

	/// <summary>
	/// What is worn now always goes in; what toggles add to it, as long as the avatar stays under this. The addon reads each
	/// vertex in a script, and an avatar's whole wardrobe would take it ten seconds.
	/// </summary>
	const int WantedVertices = 200_000;

	/// <summary>The morph atlas is this wide.</summary>
	const int AtlasWidth = 2048;

	/// <summary>A position times three columns, plus a place.</summary>
	internal struct Affine
	{
		public Vector3 X, Y, Z, At;

		public static Affine From( Vector3 at, Rotation rotation, Vector3 scale ) => new()
		{
			X = rotation * new Vector3( scale.x, 0, 0 ),
			Y = rotation * new Vector3( 0, scale.y, 0 ),
			Z = rotation * new Vector3( 0, 0, scale.z ),
			At = at,
		};

		public readonly Vector3 Turn( Vector3 v ) => X * v.x + Y * v.y + Z * v.z;
		public readonly Vector3 Point( Vector3 v ) => Turn( v ) + At;

		/// <summary>For normals: they stay across the surface when it is stretched.</summary>
		public readonly Vector3 TurnNormal( Vector3 n ) => Vector3.Cross( Y, Z ) * n.x + Vector3.Cross( Z, X ) * n.y + Vector3.Cross( X, Y ) * n.z;

		/// <summary>This one after <paramref name="first"/>.</summary>
		public readonly Affine After( Affine first ) => new() { X = Turn( first.X ), Y = Turn( first.Y ), Z = Turn( first.Z ), At = Point( first.At ) };

		public void Add( in Affine other, float weight )
		{
			X += other.X * weight;
			Y += other.Y * weight;
			Z += other.Z * weight;
			At += other.At * weight;
		}
	}

	sealed class Toggle
	{
		public string Name;
		public string Parameter;
		public bool On;
		public List<(int Renderer, bool Visible)> Renderers = new();
		public List<(int Morph, float Change)> Morphs = new();
	}

	sealed class Swing
	{
		/// <summary>The avatar's bone, then the model's once it has one.</summary>
		public int Bone;

		/// <summary>The one it hangs from among those that swing, -1 for none, and the model's bone it hangs from.</summary>
		public int Parent = -1;
		public int Anchor;
		public float Pull, Spring, Gravity;

		/// <summary>Where its end is from it, at rest: what swings.</summary>
		public Vector3 Tip;
	}

	/// <summary>
	/// Bakes an avatar. It only reads the body's model: it can run on a worker thread.
	/// </summary>
	/// <param name="values">The avatar's parameters as they are worn now, by name. Nothing for its defaults.</param>
	public static byte[] Bake( VrcAvatarBundle bundle, VrcAvatarInfo info, Model body, IReadOnlyDictionary<string, float> values )
	{
		var avatar = new VrcAvatarBody( Enumerable.Range( 0, bundle.Parents.Length ).Select( VrcAvatarBundle.BoneName ).ToList() )
		{
			Key = "sandbox",
			Info = info,
			Parents = bundle.Parents,
			Bind = bundle.Bind,
			MorphNames = Enumerable.Range( 0, bundle.MorphCount ).Select( VrcAvatarBundle.MorphName ).ToList(),
			Parts = Array.Empty<VrcAvatarBody.Part>(),
			MaterialData = bundle.Materials,
		};

		var match = new VrcBodyMatch( avatar, body );
		if ( !match.AvatarOf.ContainsKey( "Hips" ) || !match.AvatarOf.ContainsKey( "Head" ) )
		{
			throw new VrcBundleException( "This avatar is not a humanoid: the normal Sandbox's body cannot move it." );
		}

		var state = new VrcAvatarState( avatar );
		var toggles = Play( avatar, state, values );
		var bodyBones = body.Bones.AllBones;

		var count = avatar.BoneCount;
		var moved = new Affine[count];
		var posed = Pose( avatar, match, state, moved );
		var fit = Fit( avatar, match, bodyBones, posed );

		// Which humanoid bone each one hangs from: it goes where that one goes
		var hips = match.AvatarOf["Hips"];
		var holder = new int[count];
		for ( var i = 0; i < count; i++ )
		{
			holder[i] = match.Source[i] >= 0 ? i : avatar.Parents[i] >= 0 ? holder[avatar.Parents[i]] : hips;
			moved[i] = fit[holder[i]].After( moved[i] );
		}

		// What is drawn: now, then after the toggles there is room for
		var parts = bundle.Parts.Where( x => x.Renderer < 0 || x.Renderer >= info.Renderers.Count || state.IsVisible( x.Renderer ) ).ToList();
		var vertices = parts.Sum( x => x.Vertices.Length );
		var left = new List<Toggle>();
		foreach ( var toggle in toggles )
		{
			var needed = toggle.Renderers.Where( x => x.Visible ).Select( x => x.Renderer ).ToHashSet();
			var added = bundle.Parts.Where( x => needed.Contains( x.Renderer ) && !parts.Contains( x ) ).ToList();
			var size = added.Sum( x => x.Vertices.Length );
			if ( size > 0 && vertices + size > WantedVertices )
			{
				left.Add( toggle );
				continue;
			}

			parts.AddRange( added );
			vertices += size;
		}

		if ( left.Count > 0 )
		{
			toggles.RemoveAll( left.Contains );
			Log.Info( $"Left out of the avatar for the normal Sandbox, as it is large enough without: {string.Join( ", ", left.Select( x => x.Name ) )}. To have one of these, wear it or leave others out of the menu before preparing the avatar." );
		}

		// The model's bones: those of the body something follows, then the ones that swing
		var names = new List<string>();
		var above = new List<int>();
		var rest = new List<Transform>();
		var outOf = new Dictionary<int, int>();

		int AddBody( int bone )
		{
			if ( outOf.TryGetValue( bone, out var known ) ) return known;

			var parent = bodyBones[bone].Parent is { } p ? AddBody( p.Index ) : -1;
			names.Add( bodyBones[bone].Name );
			above.Add( parent );
			rest.Add( bodyBones[bone].LocalTransform.WithScale( 1f ) );
			return outOf[bone] = names.Count - 1;
		}

		var place = new int[count];
		for ( var i = 0; i < count; i++ ) place[i] = AddBody( match.Source[holder[i]] );

		var swings = Swings( avatar, state, match, bundle, parts );
		foreach ( var swing in swings )
		{
			var bone = swing.Bone;
			var index = names.Count;
			swing.Tip = Tip( avatar, match, bone, swings.IndexOf( swing ), swings, i => fit[holder[i]].Point( posed[i].At ) );
			swing.Anchor = swing.Parent >= 0 ? swings[swing.Parent].Bone : place[bone];
			swing.Bone = index;
			names.Add( $"swing_{index}" );
			above.Add( swing.Anchor );
			rest.Add( new Transform( fit[holder[bone]].Point( posed[bone].At ) ) );

			// What hangs from it goes with it. One of those that swings too takes its own in its turn
			place[bone] = index;
			for ( var i = bone + 1; i < count; i++ )
			{
				if ( match.Source[i] < 0 && avatar.Parents[i] >= bone && place[avatar.Parents[i]] == index ) place[i] = index;
			}
		}

		// The morphs that move in the game: the mouth, the eyelids and what the toggles change
		var slots = new List<int>();
		int Slot( int morph )
		{
			if ( morph < 0 ) return -1;

			var slot = slots.IndexOf( morph );
			if ( slot >= 0 || slots.Count >= MaxMorphs ) return slot;

			slots.Add( morph );
			return slots.Count - 1;
		}

		var visemes = Enumerable.Range( 0, 15 ).Select( x => Slot( x < info.Visemes.Count ? avatar.MorphIndex( info.Visemes[x] ) : -1 ) ).ToArray();
		var blink = Slot( avatar.MorphIndex( info.BlinkMorph ) );
		foreach ( var toggle in toggles ) toggle.Morphs = toggle.Morphs.Select( x => (Morph: Slot( x.Morph ), x.Change) ).Where( x => x.Morph >= 0 ).ToList();

		// What is left of one that only changed what is not here is a button that does nothing
		toggles.RemoveAll( x => x.Renderers.Count == 0 && x.Morphs.Count == 0 );
		var (groups, visible, shown) = Group( info, state, parts, toggles );

		using var stream = new MemoryStream();
		using var w = new BinaryWriter( stream );
		w.Write( string.IsNullOrWhiteSpace( info.DisplayName ) ? "Avatar" : info.DisplayName.Trim().Truncate( 100 ) );

		w.Write( names.Count );
		for ( var i = 0; i < names.Count; i++ )
		{
			var local = above[i] < 0 ? rest[i] : rest[above[i]].ToLocal( rest[i] );
			w.Write( names[i] );
			w.Write( above[i] );
			Write( w, local.Position );
			w.Write( local.Rotation.x );
			w.Write( local.Rotation.y );
			w.Write( local.Rotation.z );
			w.Write( local.Rotation.w );
		}

		w.Write( swings.Count );
		foreach ( var swing in swings )
		{
			w.Write( swing.Bone );
			w.Write( swing.Anchor );
			w.Write( swing.Parent );
			w.Write( swing.Pull );
			w.Write( swing.Spring );
			w.Write( swing.Gravity );
			Write( w, swing.Tip );
		}

		w.Write( slots.Count );
		foreach ( var viseme in visemes ) w.Write( viseme );
		w.Write( blink );

		w.Write( visible.Count );
		foreach ( var group in visible ) w.Write( group );

		w.Write( toggles.Count );
		for ( var t = 0; t < toggles.Count; t++ )
		{
			var toggle = toggles[t];
			w.Write( toggle.Name );
			w.Write( toggle.Parameter );
			w.Write( toggle.On );
			w.Write( shown[t].Count );
			foreach ( var (group, shows) in shown[t] )
			{
				w.Write( group );
				w.Write( shows );
			}

			w.Write( toggle.Morphs.Count );
			foreach ( var (morph, change) in toggle.Morphs )
			{
				w.Write( morph );
				w.Write( change );
			}
		}

		// The textures come before the meshes: the addon makes the materials first
		var looks = new VrcSandboxMaterials( bundle, info, state );
		var meshes = parts.Select( x => looks.Of( x, false ) ).ToList();
		var outlines = parts.Select( x => looks.Outlined( x ) ? looks.Of( x, true ) : -1 ).ToList();
		looks.Write( w );

		WriteGeometry( w, bundle, info, state, parts, meshes, outlines, looks, moved, place, slots, groups );
		w.Write( Magic );
		w.Flush();

		// What it is in the clear, and the rest packed: the players around get it from one another
		using var packed = new MemoryStream();
		packed.Write( BitConverter.GetBytes( Magic ) );
		packed.Write( BitConverter.GetBytes( Version ) );
		using ( var gzip = new GZipStream( packed, CompressionLevel.Optimal, true ) )
		{
			stream.Position = 0;
			stream.CopyTo( gzip );
		}

		return packed.ToArray();
	}

	static void Write( BinaryWriter w, Vector3 v )
	{
		w.Write( v.x );
		w.Write( v.y );
		w.Write( v.z );
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The expressions

	/// <summary>
	/// Brings the avatar to what its parameters say, then presses each toggle of its menu to see what changes.
	/// </summary>
	static List<Toggle> Play( VrcAvatarBody avatar, VrcAvatarState state, IReadOnlyDictionary<string, float> values )
	{
		var toggles = new List<Toggle>();
		if ( VrcAnimatorProgram.From( avatar ) is not { } program ) return toggles;

		var parameters = new VrcAvatarParameters( avatar.Info.Parameters );
		if ( values is not null )
		{
			foreach ( var (name, value) in values ) parameters.Set( name, value );
		}

		parameters.Set( "IsLocal", 1f );
		parameters.Set( "Grounded", 1f );
		parameters.Set( "Upright", 1f );
		parameters.Set( "TrackingType", 3f );

		// What hands do is not part of how the avatar looks
		foreach ( var gesture in new[] { "GestureLeft", "GestureRight", "GestureLeftWeight", "GestureRightWeight" } ) parameters.Set( gesture, 0f );

		var player = new VrcAnimatorPlayer( program, avatar, state, parameters ) { IsLocal = true };
		player.Settle();

		(bool[] Visible, float[] Morphs) Look() => (Enumerable.Range( 0, avatar.Info.Renderers.Count ).Select( state.IsVisible ).ToArray(), state.Morphs.ToArray());
		var before = Look();
		var bones = state.Bones?.ToArray();

		foreach ( var control in Controls( avatar.Info ) )
		{
			if ( toggles.Count >= MaxToggles ) break;
			if ( !parameters.Has( control.Parameter ) || toggles.Any( x => x.Parameter == control.Parameter && x.Name == control.Name ) ) continue;

			var kept = avatar.Info.Parameters.Select( ( _, i ) => parameters.Get( i ) ).ToArray();
			var on = parameters.Get( control.Parameter ) == control.Value;
			parameters.Set( control.Parameter, on ? 0f : control.Value );
			player.Settle();
			var after = Look();

			var toggle = new Toggle { Name = (control.Name ?? control.Parameter).Trim().Truncate( 60 ), Parameter = control.Parameter, On = on };
			for ( var r = 0; r < after.Visible.Length; r++ )
			{
				if ( after.Visible[r] != before.Visible[r] ) toggle.Renderers.Add( (r, after.Visible[r]) );
			}

			for ( var m = 0; m < after.Morphs.Length; m++ )
			{
				var change = after.Morphs[m] - before.Morphs[m];
				if ( MathF.Abs( change ) > 0.01f ) toggle.Morphs.Add( (m, change) );
			}

			if ( toggle.Renderers.Count > 0 || toggle.Morphs.Count > 0 ) toggles.Add( toggle );

			for ( var i = 0; i < kept.Length; i++ ) parameters.Set( i, kept[i] );
			player.Settle();
		}

		// Some avatars do not come back to exactly where they were: the look that is baked is the first one
		for ( var m = 0; m < before.Morphs.Length; m++ ) state.Morphs[m] = before.Morphs[m];
		if ( bones is not null ) state.Bones = bones;
		return toggles;
	}

	/// <summary>The toggles of the avatar's menus, those of the menus inside it too.</summary>
	static List<VrcMenuControl> Controls( VrcAvatarInfo info )
	{
		var met = new HashSet<int>();
		var found = new List<VrcMenuControl>();
		if ( info.Menus is { Count: > 0 } ) Walk( 0 );
		return found;

		void Walk( int menu )
		{
			if ( menu < 0 || menu >= info.Menus.Count || !met.Add( menu ) || info.Menus[menu]?.Controls is not { } controls ) return;

			foreach ( var control in controls )
			{
				if ( control.Type == "Toggle" && !string.IsNullOrEmpty( control.Parameter ) ) found.Add( control );
				else if ( control.Type == "SubMenu" ) Walk( control.Menu );
			}
		}
	}

	/// <summary>
	/// Puts together the renderers that toggles show and hide alike. One no toggle touches is in no group at all.
	/// </summary>
	/// <returns>The group of each renderer, whether each group shows now, and the groups each toggle changes.</returns>
	static (Dictionary<int, int> Groups, List<bool> Visible, List<List<(int Group, bool Visible)>> Shown) Group( VrcAvatarInfo info, VrcAvatarState state, List<VrcAvatarBundle.PartData> parts, List<Toggle> toggles )
	{
		var groups = new Dictionary<int, int>();
		var visible = new List<bool>();
		var known = new Dictionary<string, int>();
		var shown = toggles.Select( _ => new List<(int, bool)>() ).ToList();
		foreach ( var renderer in parts.Select( x => x.Renderer ).Where( x => x >= 0 && x < info.Renderers.Count ).Distinct().OrderBy( x => x ) )
		{
			var changes = new List<(int Toggle, bool Visible)>();
			for ( var t = 0; t < toggles.Count; t++ )
			{
				foreach ( var (changed, shows) in toggles[t].Renderers )
				{
					if ( changed == renderer ) changes.Add( (t, shows) );
				}
			}

			if ( changes.Count == 0 ) continue;

			var key = $"{state.IsVisible( renderer )} {string.Join( " ", changes )}";
			if ( !known.TryGetValue( key, out var group ) )
			{
				if ( visible.Count >= MaxGroups )
				{
					// Only what shows now stays, for good
					if ( !state.IsVisible( renderer ) ) parts.RemoveAll( x => x.Renderer == renderer );
					continue;
				}

				known[key] = group = visible.Count;
				visible.Add( state.IsVisible( renderer ) );
				foreach ( var (toggle, shows) in changes ) shown[toggle].Add( (group, shows) );
			}

			groups[renderer] = group;
		}

		return (groups, visible, shown);
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The skeleton

	/// <summary>
	/// Where what the animations hold leaves each bone, in the avatar's own space. <paramref name="moved"/> gets how that
	/// moves the vertices that follow it.
	/// </summary>
	static Affine[] Pose( VrcAvatarBody avatar, VrcBodyMatch match, VrcAvatarState state, Affine[] moved )
	{
		var posed = new Affine[avatar.BoneCount];
		for ( var i = 0; i < posed.Length; i++ )
		{
			var parent = avatar.Parents[i];
			var bind = avatar.Bind[i];
			var local = parent < 0 ? bind : avatar.Bind[parent].ToLocal( bind );
			var position = local.Position;
			var rotation = local.Rotation;
			var scale = Vector3.One;
			if ( parent >= 0 && state.Bones is { } bones && i < bones.Length )
			{
				// The body turns the bones that follow it, whatever an animation says
				var held = bones[i];
				if ( held.HasPosition && VrcUnitySpace.IsFinite( held.Position ) ) position = held.Position;
				if ( held.HasRotation && VrcUnitySpace.IsFinite( held.Rotation ) && match.Source[i] < 0 ) rotation = VrcUnitySpace.Normal( held.Rotation );
				if ( held.HasScale && VrcUnitySpace.IsFinite( held.Scale ) ) scale = held.Scale;
			}

			var own = Affine.From( position, rotation, scale );
			posed[i] = parent < 0 ? own : posed[parent].After( own );

			var back = bind.Rotation.Inverse;
			moved[i] = posed[i].After( Affine.From( back * -bind.Position, back, Vector3.One ) );
		}

		return posed;
	}

	/// <summary>
	/// For each humanoid bone, what brings the avatar's joint onto the body's and the next joint with it: a limb is turned
	/// along the body's and gets its length, and keeps the avatar's thickness.
	/// </summary>
	static Dictionary<int, Affine> Fit( VrcAvatarBody avatar, VrcBodyMatch match, IReadOnlyList<BoneCollection.Bone> bones, Affine[] posed )
	{
		var fit = new Dictionary<int, Affine>();
		Vector3 Body( string humanoid ) => bones[match.BodyOf[humanoid]].LocalTransform.Position;
		Vector3 Own( string humanoid ) => posed[match.AvatarOf[humanoid]].At;
		Rotation Turn( string humanoid )
		{
			var bone = match.AvatarOf[humanoid];
			return bones[match.BodyOf[humanoid]].LocalTransform.Rotation * match.Offset[bone] * avatar.Bind[bone].Rotation.Inverse;
		}

		foreach ( var (humanoid, bone) in match.AvatarOf )
		{
			var side = humanoid.StartsWith( "Left" ) ? "Left" : humanoid.StartsWith( "Right" ) ? "Right" : "";
			var role = humanoid[side.Length..];

			if ( role == "Foot" || (role == "Toes" && match.AvatarOf.ContainsKey( $"{side}Foot" )) )
			{
				fit[bone] = FitFoot( Own( $"{side}Foot" ), Body( $"{side}Foot" ), Turn( $"{side}Foot" ), match.Scale );
				continue;
			}

			var size = match.Scale;
			var from = Own( humanoid );
			var to = Body( humanoid );

			// Hands take the size of the body's: its fingers are where they are
			var hand = $"{side}Hand";
			var knuckle = $"{side}MiddleProximal";
			if ( (role == "Hand" || IsFinger( role )) && match.AvatarOf.ContainsKey( hand ) && match.AvatarOf.ContainsKey( knuckle ) )
			{
				var ratio = Body( hand ).Distance( Body( knuckle ) ) / MathF.Max( 0.01f, Own( hand ).Distance( Own( knuckle ) ) );
				size = ratio.Clamp( size * 0.7f, size * 1.4f );
			}

			var map = Affine.From( Vector3.Zero, Turn( humanoid ), size );
			if ( Next( role ).Select( x => side + x ).FirstOrDefault( match.AvatarOf.ContainsKey ) is { } next )
			{
				var here = Own( next ) - from;
				var there = Body( next ) - to;
				if ( here.Length > 0.05f )
				{
					// What is missing, along the bone only
					var missing = (there - map.Turn( here )) / here.LengthSquared;
					map.X += missing * here.x;
					map.Y += missing * here.y;
					map.Z += missing * here.z;
				}
			}

			map.At = to - map.Turn( from );
			fit[bone] = map;
		}

		return fit;
	}

	/// <summary>A foot and its toes are one piece, from the body's ankle to the ground, whatever the shoe.</summary>
	static Affine FitFoot( Vector3 from, Vector3 to, Rotation turn, float size )
	{
		var map = Affine.From( Vector3.Zero, turn, size );
		map.X = map.X.WithZ( 0f );
		map.Y = map.Y.WithZ( 0f );
		map.Z = new Vector3( 0f, 0f, from.z > 0.05f ? (to.z / from.z).Clamp( size * 0.3f, size * 3f ) : size );
		map.At = to - map.Turn( from );
		return map;
	}

	static bool IsFinger( string role ) => role.EndsWith( "Proximal" ) || role.EndsWith( "Intermediate" ) || role.EndsWith( "Distal" );

	/// <summary>The joint a bone leads to, the first of these the avatar has.</summary>
	static string[] Next( string role )
	{
		if ( role.EndsWith( "Proximal" ) ) return [role.Replace( "Proximal", "Intermediate" )];
		if ( role.EndsWith( "Intermediate" ) ) return [role.Replace( "Intermediate", "Distal" )];

		return role switch
		{
			"Hips" => ["Spine"],
			"Spine" => ["Chest", "UpperChest", "Neck", "Head"],
			"Chest" => ["UpperChest", "Neck", "Head"],
			"UpperChest" => ["Neck", "Head"],
			"Neck" => ["Head"],
			"Shoulder" => ["UpperArm"],
			"UpperArm" => ["LowerArm"],
			"LowerArm" => ["Hand"],
			"Hand" => ["MiddleProximal"],
			"UpperLeg" => ["LowerLeg"],
			"LowerLeg" => ["Foot"],
			_ => [],
		};
	}

	/// <summary>
	/// The few bones that go on swinging: those of the PhysBones that carry the most of what is seen.
	/// </summary>
	static List<Swing> Swings( VrcAvatarBody avatar, VrcAvatarState state, VrcBodyMatch match, VrcAvatarBundle bundle, List<VrcAvatarBundle.PartData> parts )
	{
		var info = avatar.Info;
		var count = avatar.BoneCount;
		var weight = new float[count];
		foreach ( var part in parts )
		{
			if ( part.Renderer >= 0 && !state.IsVisible( part.Renderer ) ) continue;

			var bones = BonesOf( bundle, part );
			foreach ( var vertex in part.Vertices )
			{
				weight[bones[vertex.Bones.r]] += vertex.Weights.r / 255f;
				weight[bones[vertex.Bones.g]] += vertex.Weights.g / 255f;
				weight[bones[vertex.Bones.b]] += vertex.Weights.b / 255f;
				weight[bones[vertex.Bones.a]] += vertex.Weights.a / 255f;
			}
		}

		var chains = new List<(VrcPhysBoneDefinition Definition, List<int> Bones, float Weight)>();
		var taken = new bool[count];
		for ( var p = 0; p < info.PhysBones.Count; p++ )
		{
			var definition = info.PhysBones[p];
			var root = avatar.BoneIndex( definition.Root );
			if ( root < 0 || taken[root] || !state.PhysBones[p] || !state.IsActive( definition.Object ) ) continue;

			var ignored = (definition.Ignore ?? new()).Select( avatar.BoneIndex ).ToHashSet();
			var under = new HashSet<int> { root };
			for ( var i = root + 1; i < count; i++ )
			{
				if ( under.Contains( avatar.Parents[i] ) && !ignored.Contains( i ) && match.Source[i] < 0 && !taken[i] ) under.Add( i );
			}

			var bones = under.Where( x => match.Source[x] < 0 ).OrderBy( x => x ).ToList();
			var carried = bones.Sum( x => weight[x] );
			if ( carried < 20f ) continue;

			foreach ( var bone in bones ) taken[bone] = true;
			chains.Add( (definition, bones, carried) );
		}

		var swings = new List<Swing>();
		foreach ( var (definition, bones, _) in chains.OrderByDescending( x => x.Weight ) )
		{
			// A bone in two, or in three, is enough for a long chain to bend
			var step = bones.Count > 24 ? 3 : bones.Count > 8 ? 2 : 1;
			var depth = new Dictionary<int, int>();
			var kept = new List<int>();
			foreach ( var bone in bones )
			{
				depth[bone] = depth.TryGetValue( avatar.Parents[bone], out var before ) ? before + 1 : 0;
				if ( depth[bone] % step == 0 ) kept.Add( bone );
			}

			if ( swings.Count + kept.Count > MaxSwinging ) continue;

			var index = new Dictionary<int, int>();
			foreach ( var bone in kept )
			{
				var parent = -1;
				for ( var up = avatar.Parents[bone]; up >= 0 && parent < 0 && depth.ContainsKey( up ); up = avatar.Parents[up] ) parent = index.GetValueOrDefault( up, -1 );

				index[bone] = swings.Count;
				swings.Add( new Swing
				{
					Bone = bone,
					Parent = parent,
					Pull = VrcUnitySpace.Safe( definition.Pull, 0f, 1f ),
					Spring = VrcUnitySpace.Safe( definition.Spring, 0f, 1f ),
					Gravity = VrcUnitySpace.Safe( definition.Gravity, -1f, 1f ),
				} );
			}
		}

		return swings;
	}

	/// <summary>
	/// What a swinging bone points at: the next ones that swing, the last bone under it, or on from what it hangs from.
	/// </summary>
	static Vector3 Tip( VrcAvatarBody avatar, VrcBodyMatch match, int bone, int number, List<Swing> swings, Func<int, Vector3> at )
	{
		var next = Enumerable.Range( 0, swings.Count ).Where( x => swings[x].Parent == number && x != number ).Select( x => at( swings[x].Bone ) ).ToList();
		if ( next.Count > 0 ) return next.Aggregate( Vector3.Zero, ( a, b ) => a + b ) / next.Count - at( bone );

		var last = bone;
		for ( var i = bone + 1; i < avatar.BoneCount; i++ )
		{
			if ( avatar.Parents[i] == last && match.Source[i] < 0 ) last = i;
		}

		var tip = at( last ) - at( bone );
		if ( tip.Length < 0.5f && avatar.Parents[bone] >= 0 ) tip = at( bone ) - at( avatar.Parents[bone] );
		return tip.Length < 0.5f ? Vector3.Down * 3f : tip;
	}

	/// <summary>The skeleton's bones a part's vertices count theirs in.</summary>
	static int[] BonesOf( VrcAvatarBundle bundle, VrcAvatarBundle.PartData part )
	{
		var number = Array.IndexOf( bundle.Parts, part );
		return bundle.Models.First( x => x.Parts.Contains( number ) ).Bones;
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The meshes

	/// <summary>A part as the avatar is now, fitted to the body.</summary>
	sealed class Fitted
	{
		public VrcAvatarBundle.PartData Part;
		public Vector3[] Positions;
		public Vector3[] Normals;
		public Vector4[] Tangents;
		public Affine[] Moves;

		/// <summary>Each vertex's row among those of the part that morphs move, from 1. 0 for one that none moves.</summary>
		public int[] Rows;
	}

	static void WriteGeometry( BinaryWriter w, VrcAvatarBundle bundle, VrcAvatarInfo info, VrcAvatarState state, List<VrcAvatarBundle.PartData> parts, List<int> meshes, List<int> outlines, VrcSandboxMaterials looks, Affine[] moved, int[] place, List<int> slots, Dictionary<int, int> groups )
	{
		var fitted = parts.Select( x => FitPart( x, BonesOf( bundle, x ), state, moved ) ).ToList();
		WriteMorphs( w, fitted, slots );

		w.Write( parts.Count + outlines.Count( x => x >= 0 ) );
		for ( var p = 0; p < fitted.Count; p++ )
		{
			var part = fitted[p].Part;
			var bones = BonesOf( bundle, part );
			var bytes = new byte[part.Vertices.Length * VrcSandboxVertex.Bytes];
			var bounds = new BBox( fitted[p].Positions[0], fitted[p].Positions[0] );
			for ( var i = 0; i < part.Vertices.Length; i++ )
			{
				bounds = bounds.AddPoint( fitted[p].Positions[i] );
				VrcSandboxVertex.Pack( bytes.AsSpan( i * VrcSandboxVertex.Bytes ), part.Vertices[i], fitted[p].Positions[i], fitted[p].Normals[i], fitted[p].Tangents[i], fitted[p].Rows[i], p, bones, place );
			}

			var insideOut = looks.InsideOut( part );
			var used = part.Morphs.Select( x => slots.IndexOf( x.Morph ) ).Where( x => x >= 0 ).Distinct().OrderBy( x => x ).ToList();
			WriteMesh( meshes[p], insideOut, false );

			// The outline is the part again, turned over: no vertices are the ones before
			if ( outlines[p] >= 0 ) WriteMesh( outlines[p], !insideOut, true );

			void WriteMesh( int material, bool turned, bool again )
			{
				var indices = new byte[part.Indices.Length * 4];
				for ( var i = 0; i + 2 < part.Indices.Length; i += 3 )
				{
					BitConverter.TryWriteBytes( indices.AsSpan( i * 4 ), part.Indices[i] );
					BitConverter.TryWriteBytes( indices.AsSpan( i * 4 + 4 ), part.Indices[turned ? i + 2 : i + 1] );
					BitConverter.TryWriteBytes( indices.AsSpan( i * 4 + 8 ), part.Indices[turned ? i + 1 : i + 2] );
				}

				w.Write( material );
				w.Write( groups.GetValueOrDefault( part.Renderer, -1 ) );
				Write( w, bounds.Mins );
				Write( w, bounds.Maxs );
				w.Write( used.Count );
				foreach ( var slot in used ) w.Write( slot );
				w.Write( again ? 0 : part.Vertices.Length );
				if ( !again ) w.Write( bytes );
				w.Write( part.Indices.Length );
				w.Write( indices );
			}
		}
	}

	static Fitted FitPart( VrcAvatarBundle.PartData part, int[] bones, VrcAvatarState state, Affine[] moved )
	{
		var count = part.Vertices.Length;
		var fitted = new Fitted
		{
			Part = part,
			Positions = part.Vertices.Select( x => x.Position ).ToArray(),
			Normals = new Vector3[count],
			Tangents = new Vector4[count],
			Moves = new Affine[count],
			Rows = new int[count],
		};

		foreach ( var morph in part.Morphs )
		{
			var weight = state.Morphs[morph.Morph];
			if ( MathF.Abs( weight ) < 0.001f ) continue;

			foreach ( var delta in morph.Deltas ) fitted.Positions[delta.VertexIndex] += delta.PositionDelta * weight;
		}

		for ( var i = 0; i < count; i++ )
		{
			var v = part.Vertices[i];
			var total = MathF.Max( 1f, v.Weights.r + v.Weights.g + v.Weights.b + v.Weights.a );
			var move = new Affine();
			if ( v.Weights.r > 0 ) move.Add( moved[bones[v.Bones.r]], v.Weights.r / total );
			if ( v.Weights.g > 0 ) move.Add( moved[bones[v.Bones.g]], v.Weights.g / total );
			if ( v.Weights.b > 0 ) move.Add( moved[bones[v.Bones.b]], v.Weights.b / total );
			if ( v.Weights.a > 0 ) move.Add( moved[bones[v.Bones.a]], v.Weights.a / total );

			var normal = move.TurnNormal( v.Normal ).Normal;
			var tangent = move.Turn( new Vector3( v.Tangent.x, v.Tangent.y, v.Tangent.z ) );
			tangent = (tangent - normal * Vector3.Dot( tangent, normal )).Normal;
			if ( tangent.Length < 0.5f ) tangent = Vector3.Cross( normal, MathF.Abs( normal.z ) < 0.9f ? Vector3.Up : Vector3.Forward ).Normal;

			fitted.Moves[i] = move;
			fitted.Positions[i] = move.Point( fitted.Positions[i] );
			fitted.Normals[i] = normal;
			fitted.Tangents[i] = new Vector4( tangent.x, tangent.y, tangent.z, v.Tangent.w );
		}

		return fitted;
	}

	/// <summary>
	/// The morphs go into a texture the addon's shader reads, as a script cannot give a mesh any. It starts with a table:
	/// for each part and each morph, where what the morph does to that part is, and from which row of the part for how many.
	/// A row is one of the part's vertices that morphs move, and holds how far, along the vertex's own tangent, the
	/// direction across both, and its normal.
	/// </summary>
	static void WriteMorphs( BinaryWriter w, List<Fitted> fitted, List<int> slots )
	{
		var moves = new List<Vector3>();
		var table = new int[fitted.Count * slots.Count * 3];
		for ( var p = 0; p < fitted.Count; p++ )
		{
			var part = fitted[p];
			var rows = 0;
			foreach ( var morph in part.Part.Morphs.OrderBy( x => slots.IndexOf( x.Morph ) ) )
			{
				var slot = slots.IndexOf( morph.Morph );
				if ( slot < 0 ) continue;

				// Numbered as they come, a morph's vertices are close together and those of the mouth are shared by all its morphs
				var deltas = morph.Deltas.Where( x => x.PositionDelta.Length > 0.002f ).ToList();
				if ( deltas.Count == 0 ) continue;
				foreach ( var delta in deltas )
				{
					if ( part.Rows[delta.VertexIndex] == 0 ) part.Rows[delta.VertexIndex] = ++rows;
				}

				var first = deltas.Min( x => part.Rows[x.VertexIndex] );
				var block = new Vector3[deltas.Max( x => part.Rows[x.VertexIndex] ) - first + 1];
				foreach ( var delta in deltas )
				{
					var i = delta.VertexIndex;
					var move = part.Moves[i].Turn( delta.PositionDelta );
					var normal = part.Normals[i];
					var tangent = new Vector3( part.Tangents[i].x, part.Tangents[i].y, part.Tangents[i].z );
					block[part.Rows[i] - first] = new Vector3( Vector3.Dot( move, tangent ), Vector3.Dot( move, Vector3.Cross( normal, tangent ) ), Vector3.Dot( move, normal ) );
				}

				var at = (p * slots.Count + slot) * 3;
				table[at] = moves.Count;
				table[at + 1] = first;
				table[at + 2] = block.Length;
				moves.AddRange( block );
			}
		}

		// Two texels for each place of the table. Numbers are in two halves: a half float counts to 2048
		var start = fitted.Count * slots.Count * 2;
		var height = Math.Max( 1, (start + moves.Count + AtlasWidth - 1) / AtlasWidth );
		if ( height > 8192 ) throw new VrcBundleException( "The avatar's toggles change too many shapes for the normal Sandbox." );

		var atlas = new byte[AtlasWidth * height * 8];
		void Put( int texel, int channel, float value ) => BitConverter.TryWriteBytes( atlas.AsSpan( texel * 8 + channel * 2 ), (Half)value );
		for ( var i = 0; i < table.Length; i += 3 )
		{
			var texel = i / 3 * 2;
			var at = start + table[i];
			Put( texel, 0, at / 2048 );
			Put( texel, 1, at % 2048 );
			Put( texel, 2, table[i + 1] / 2048 );
			Put( texel, 3, table[i + 1] % 2048 );
			Put( texel + 1, 0, table[i + 2] / 2048 );
			Put( texel + 1, 1, table[i + 2] % 2048 );
		}

		for ( var i = 0; i < moves.Count; i++ )
		{
			Put( start + i, 0, moves[i].x );
			Put( start + i, 1, moves[i].y );
			Put( start + i, 2, moves[i].z );
		}

		w.Write( AtlasWidth );
		w.Write( height );
		w.Write( atlas );
	}
}

/// <summary>
/// A vertex in the engine's own Vertex, the one such type a script can fill. Its fields are used for what the addon's
/// layout says they are, not for what they are called: place, bones, normal, both texture coordinates, the row in the
/// morph atlas and the part it is of, colour, weights, tangent.
/// </summary>
internal static class VrcSandboxVertex
{
	public const int Bytes = 76;

	public static void Pack( Span<byte> to, VrcAvatarBundle.Vertex v, Vector3 position, Vector3 normal, Vector4 tangent, int row, int part, int[] bones, int[] place )
	{
		var bone = new[] { -1, -1, -1, -1 };
		var weight = new int[4];
		Merge( bone, weight, place[bones[v.Bones.r]], v.Weights.r );
		Merge( bone, weight, place[bones[v.Bones.g]], v.Weights.g );
		Merge( bone, weight, place[bones[v.Bones.b]], v.Weights.b );
		Merge( bone, weight, place[bones[v.Bones.a]], v.Weights.a );

		// The heaviest first. The last is then too light for the four bytes, which the script holds as a float, to be one
		// that is not a number
		for ( var i = 0; i < 3; i++ )
		{
			for ( var j = i + 1; j < 4; j++ )
			{
				if ( weight[j] <= weight[i] ) continue;
				(weight[i], weight[j]) = (weight[j], weight[i]);
				(bone[i], bone[j]) = (bone[j], bone[i]);
			}
		}

		var sum = weight[0] + weight[1] + weight[2] + weight[3];
		if ( sum == 0 ) bone[0] = place[bones[v.Bones.r]];
		weight[0] += 255 - sum;

		Put( to, position );
		for ( var i = 0; i < 4; i++ ) to[12 + i] = (byte)Math.Max( 0, bone[i] );
		Put( to[16..], normal );
		BitConverter.TryWriteBytes( to[28..], v.Uv.x );
		BitConverter.TryWriteBytes( to[32..], v.Uv.y );
		BitConverter.TryWriteBytes( to[36..], v.Uv2.x );
		BitConverter.TryWriteBytes( to[40..], v.Uv2.y );
		BitConverter.TryWriteBytes( to[44..], (float)row );
		BitConverter.TryWriteBytes( to[48..], (float)part );
		to[52] = v.Color.r;
		to[53] = v.Color.g;
		to[54] = v.Color.b;
		to[55] = Math.Min( v.Color.a, (byte)254 );
		for ( var i = 0; i < 4; i++ ) to[56 + i] = (byte)weight[i];
		Put( to[60..], new Vector3( tangent.x, tangent.y, tangent.z ) );
		BitConverter.TryWriteBytes( to[72..], tangent.w );
	}

	static void Merge( int[] bones, int[] weights, int bone, int weight )
	{
		if ( weight == 0 ) return;

		for ( var i = 0; i < 4; i++ )
		{
			if ( bones[i] != bone && bones[i] >= 0 ) continue;

			bones[i] = bone;
			weights[i] += weight;
			return;
		}
	}

	static void Put( Span<byte> to, Vector3 v )
	{
		BitConverter.TryWriteBytes( to, v.x );
		BitConverter.TryWriteBytes( to[4..], v.y );
		BitConverter.TryWriteBytes( to[8..], v.z );
	}
}
