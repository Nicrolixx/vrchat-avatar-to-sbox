namespace Boxchat.FaceBridge;

/// <summary>
/// Eye and face tracking from programs that talk to VRChat without VRCFaceTracking, turned into what VRCFaceTracking
/// would send (<see cref="UnifiedFace"/>):
///
/// - Steam Link (Meta Quest Pro): "/sl/eyeTrackedGazePoint" and "/sl/xrfb/facew/..." (Meta's face expressions), on its
///   "Custom" OSC port 9015 or its VRChat port 9000. The mapping is the one of LinkFT, VRCFaceTracking's Steam Link
///   module (https://github.com/ykeara/LinkFT, MIT).
/// - VRChat's own eye tracking OSC, "/tracking/eye/..." (ALVR's "VRChat Eye OSC", Pico, Vive and others).
/// - VRChat's own face tracking OSC, "/tracking/face/v1": one blob, 14 eye bytes then the 88 Unified Expressions.
///
/// VRCFaceTracking itself sends "/tracking/eye/..." along with the avatar parameters: while it talks, these are left
/// alone (<see cref="Silence"/>).
/// </summary>
public sealed class NativeSources
{
	/// <summary>A source that has said nothing for this long no longer tracks.</summary>
	const long Timeout = 1000;

	const string SteamLinkFace = "/sl/xrfb/facew/";

	/// <summary>Meta's face expressions (XR_FB_face_tracking) as LinkFT maps them to Unified Expressions.</summary>
	static readonly Dictionary<string, Shape[]> SteamLinkShapes = new( StringComparer.Ordinal )
	{
		["BrowLowererL"] = [Shape.BrowPinchLeft, Shape.BrowLowererLeft],
		["BrowLowererR"] = [Shape.BrowPinchRight, Shape.BrowLowererRight],
		["CheekPuffL"] = [Shape.CheekPuffLeft],
		["CheekPuffR"] = [Shape.CheekPuffRight],
		["CheekRaiserL"] = [Shape.CheekSquintLeft],
		["CheekRaiserR"] = [Shape.CheekSquintRight],
		["CheekSuckL"] = [Shape.CheekSuckLeft],
		["CheekSuckR"] = [Shape.CheekSuckRight],
		["ChinRaiserB"] = [Shape.MouthRaiserLower],
		["ChinRaiserT"] = [Shape.MouthRaiserUpper],
		["DimplerL"] = [Shape.MouthDimpleLeft],
		["DimplerR"] = [Shape.MouthDimpleRight],
		["InnerBrowRaiserL"] = [Shape.BrowInnerUpLeft],
		["InnerBrowRaiserR"] = [Shape.BrowInnerUpRight],
		["JawDrop"] = [Shape.JawOpen],
		["JawSidewaysLeft"] = [Shape.JawLeft],
		["JawSidewaysRight"] = [Shape.JawRight],
		["JawThrust"] = [Shape.JawForward],
		["LidTightenerL"] = [Shape.EyeSquintLeft],
		["LidTightenerR"] = [Shape.EyeSquintRight],
		["LipCornerDepressorL"] = [Shape.MouthFrownLeft],
		["LipCornerDepressorR"] = [Shape.MouthFrownRight],
		["LipCornerPullerL"] = [Shape.MouthCornerPullLeft, Shape.MouthCornerSlantLeft],
		["LipCornerPullerR"] = [Shape.MouthCornerPullRight, Shape.MouthCornerSlantRight],
		["LipFunnelerLB"] = [Shape.LipFunnelLowerLeft],
		["LipFunnelerLT"] = [Shape.LipFunnelUpperLeft],
		["LipFunnelerRB"] = [Shape.LipFunnelLowerRight],
		["LipFunnelerRT"] = [Shape.LipFunnelUpperRight],
		["LipPressorL"] = [Shape.MouthPressLeft],
		["LipPressorR"] = [Shape.MouthPressRight],
		["LipPuckerL"] = [Shape.LipPuckerLowerLeft, Shape.LipPuckerUpperLeft],
		["LipPuckerR"] = [Shape.LipPuckerLowerRight, Shape.LipPuckerUpperRight],
		["LipStretcherL"] = [Shape.MouthStretchLeft],
		["LipStretcherR"] = [Shape.MouthStretchRight],
		["LipSuckLB"] = [Shape.LipSuckLowerLeft],
		["LipSuckLT"] = [Shape.LipSuckUpperLeft],
		["LipSuckRB"] = [Shape.LipSuckLowerRight],
		["LipSuckRT"] = [Shape.LipSuckUpperRight],
		["LipTightenerL"] = [Shape.MouthTightenerLeft],
		["LipTightenerR"] = [Shape.MouthTightenerRight],
		["LipsToward"] = [Shape.MouthClosed],
		["LowerLipDepressorL"] = [Shape.MouthLowerDownLeft],
		["LowerLipDepressorR"] = [Shape.MouthLowerDownRight],
		["MouthLeft"] = [Shape.MouthLowerLeft, Shape.MouthUpperLeft],
		["MouthRight"] = [Shape.MouthLowerRight, Shape.MouthUpperRight],
		["NoseWrinklerL"] = [Shape.NoseSneerLeft],
		["NoseWrinklerR"] = [Shape.NoseSneerRight],
		["OuterBrowRaiserL"] = [Shape.BrowOuterUpLeft],
		["OuterBrowRaiserR"] = [Shape.BrowOuterUpRight],
		["TongueOut"] = [Shape.TongueOut],
		["TongueRetreat"] = [Shape.TongueBendDown],
		["TongueTipAlveolar"] = [Shape.TongueCurlUp],
		["UpperLidRaiserL"] = [Shape.EyeWideLeft],
		["UpperLidRaiserR"] = [Shape.EyeWideRight],
		["UpperLipRaiserL"] = [Shape.MouthUpperUpLeft],
		["UpperLipRaiserR"] = [Shape.MouthUpperUpRight],
	};

	public enum Kind { None, SteamLink, VrchatEyes, VrchatFace }

	readonly UnifiedFace _face = new();
	readonly float[] _shapes = new float[(int)Shape.Count];
	Eye _left = new() { Openness = 1f };
	Eye _right = new() { Openness = 1f };
	float _closedLeft;
	float _closedRight;
	long _eyesAt = -1;
	long _faceAt = -1;
	Kind _eyesFrom;
	Kind _faceFrom;
	bool _changed;
	bool _wasEyes;
	bool _wasFace;

	/// <summary>Until then, what VRCFaceTracking sends wins: it sends some of these too.</summary>
	public long Silence { get; set; } = -1;

	/// <summary>What tracks now, for the console.</summary>
	public Kind Eyes { get; private set; }
	public Kind Face { get; private set; }

	/// <summary>Takes a message if it is one of these sources'. False when it is not.</summary>
	public bool Take( OscMessage message, long now )
	{
		var address = message.Address;
		if ( address.StartsWith( "/sl/", StringComparison.Ordinal ) ) return TakeSteamLink( message, now );
		if ( address.StartsWith( "/tracking/eye/", StringComparison.Ordinal ) ) return TakeVrchatEyes( message, now );
		if ( address == "/tracking/face/v1" ) return TakeVrchatFace( message, now );
		return false;
	}

	bool Listened( long now ) => Silence < 0 || now >= Silence;

	bool TakeSteamLink( OscMessage message, long now )
	{
		if ( !Listened( now ) ) return true;
		var numbers = message.Numbers;

		if ( message.Address == "/sl/eyeTrackedGazePoint" )
		{
			// OpenXR's space: x right, y up, looking down -z
			if ( numbers.Length < 3 || -numbers[2] < 0.05f ) return true;
			var gaze = new Eye { X = Tangent( numbers[0] / -numbers[2] ), Y = Tangent( numbers[1] / -numbers[2] ) };
			_left.X = _right.X = gaze.X;
			_left.Y = _right.Y = gaze.Y;
			SawEyes( Kind.SteamLink, now );
			return true;
		}

		if ( !message.Address.StartsWith( SteamLinkFace, StringComparison.Ordinal ) || numbers.Length < 1 ) return true;

		var name = message.Address[SteamLinkFace.Length..];
		var weight = Math.Clamp( numbers[0], 0f, 1f );
		switch ( name )
		{
			case "EyesClosedL":
				_closedLeft = weight;
				SawEyes( Kind.SteamLink, now );
				return true;
			case "EyesClosedR":
				_closedRight = weight;
				SawEyes( Kind.SteamLink, now );
				return true;
		}

		if ( !SteamLinkShapes.TryGetValue( name, out var shapes ) ) return true;
		foreach ( var shape in shapes ) _shapes[(int)shape] = weight;
		SawFace( Kind.SteamLink, now );
		return true;
	}

	bool TakeVrchatEyes( OscMessage message, long now )
	{
		if ( !Listened( now ) ) return true;
		var n = message.Numbers;

		switch ( message.Address[14..] )
		{
			case "EyesClosedAmount" when n.Length >= 1:
				_closedLeft = _closedRight = Math.Clamp( n[0], 0f, 1f );
				break;
			// Degrees, pitch down and yaw right
			case "CenterPitchYaw" or "CenterPitchYawDist" when n.Length >= 2:
				_left = _right = Angles( n[0], n[1], _left.Openness );
				break;
			case "LeftRightPitchYaw" when n.Length >= 4:
				_left = Angles( n[0], n[1], _left.Openness );
				_right = Angles( n[2], n[3], _right.Openness );
				break;
			// Unity's space, local to the head: x right, y up, z forward
			case "CenterVec" or "CenterVecFull" when n.Length >= 3:
				if ( n[2] < 0.05f ) return true;
				_left.X = _right.X = Tangent( n[0] / n[2] );
				_left.Y = _right.Y = Tangent( n[1] / n[2] );
				break;
			case "LeftRightVec" when n.Length >= 6:
				if ( n[2] < 0.05f || n[5] < 0.05f ) return true;
				_left.X = Tangent( n[0] / n[2] );
				_left.Y = Tangent( n[1] / n[2] );
				_right.X = Tangent( n[3] / n[5] );
				_right.Y = Tangent( n[4] / n[5] );
				break;
			default:
				return true;
		}

		SawEyes( Kind.VrchatEyes, now );
		return true;
	}

	static Eye Angles( float pitch, float yaw, float openness )
	{
		const float radians = MathF.PI / 180f;
		return new Eye { X = Tangent( MathF.Tan( yaw * radians ) ), Y = Tangent( MathF.Tan( -pitch * radians ) ), Openness = openness };
	}

	/// <summary>A gaze past about 63 degrees is noise.</summary>
	static float Tangent( float value ) => float.IsFinite( value ) ? Math.Clamp( value, -2f, 2f ) : 0f;

	bool TakeVrchatFace( OscMessage message, long now )
	{
		if ( !Listened( now ) ) return true;
		if ( message.Blob is not { Length: 102 } blob ) return true;

		static float Byte( byte value ) => value / 255f;

		// The eyes as VRCFaceTracking writes them: each direction its own byte, then how closed each eye is
		_right.X = Byte( blob[0] ) - Byte( blob[1] );
		_right.Y = Byte( blob[2] ) - Byte( blob[3] );
		_left.X = Byte( blob[5] ) - Byte( blob[4] );
		_left.Y = Byte( blob[6] ) - Byte( blob[7] );
		_closedRight = Byte( blob[8] );
		_closedLeft = Byte( blob[9] );

		for ( var i = 0; i < (int)Shape.Count; i++ ) _shapes[i] = Byte( blob[14 + i] );
		SawEyes( Kind.VrchatFace, now );
		SawFace( Kind.VrchatFace, now );
		return true;
	}

	void SawEyes( Kind from, long now )
	{
		_eyesAt = now;
		_eyesFrom = from;
		_changed = true;
	}

	void SawFace( Kind from, long now )
	{
		_faceAt = now;
		_faceFrom = from;
		_changed = true;
	}

	/// <summary>
	/// Writes the parameters when something changed, or when a source went quiet. Called often, on one thread with
	/// <see cref="Take"/>.
	/// </summary>
	public void Update( long now, FaceValues values )
	{
		// VRCFaceTracking talks: its values are the ones to keep, even the switches
		if ( !Listened( now ) )
		{
			Eyes = Face = Kind.None;
			_eyesAt = _faceAt = -1;
			_changed = _wasEyes = _wasFace = false;
			return;
		}

		var eyes = _eyesAt >= 0 && now - _eyesAt < Timeout;
		var face = _faceAt >= 0 && now - _faceAt < Timeout;
		Eyes = eyes ? _eyesFrom : Kind.None;
		Face = face ? _faceFrom : Kind.None;

		if ( !_changed && eyes == _wasEyes && face == _wasFace ) return;

		// Nothing tracked before, nothing tracked still: VRCFaceTracking's values are left as they are
		if ( !eyes && !face && !_wasEyes && !_wasFace )
		{
			_changed = false;
			return;
		}

		_face.FaceStopped = !face && _wasFace;
		_changed = false;
		_wasEyes = eyes;
		_wasFace = face;

		// A face that stops tracking goes back to rest rather than staying as it was
		if ( !face ) Array.Clear( _shapes );
		Array.Copy( _shapes, _face.Shapes, _shapes.Length );
		if ( _faceFrom == Kind.SteamLink ) SteamLinkFixes( _face.Shapes );

		// Steam Link's squint shuts the eye a little more, as LinkFT has it
		var squint = _eyesFrom == Kind.SteamLink;
		_face.Left = _left with { Openness = Open( _closedLeft, squint ? _shapes[(int)Shape.EyeSquintLeft] : 0f ) };
		_face.Right = _right with { Openness = Open( _closedRight, squint ? _shapes[(int)Shape.EyeSquintRight] : 0f ) };
		_face.EyesTracked = eyes;
		_face.FaceTracked = face;

		foreach ( var (name, value, isSwitch) in _face.Parameters() ) values.SetParameter( name, value, isSwitch );
	}

	static float Open( float closed, float squint ) => 1f - Math.Clamp( closed + closed * squint, 0f, 1f );

	/// <summary>What LinkFT corrects in Meta's expressions before they become Unified Expressions.</summary>
	static void SteamLinkFixes( float[] shapes )
	{
		ref float S( Shape shape ) => ref shapes[(int)shape];

		S( Shape.MouthUpperUpLeft ) = MathF.Max( 0f, S( Shape.MouthUpperUpLeft ) - S( Shape.NoseSneerLeft ) );
		S( Shape.MouthUpperUpRight ) = MathF.Max( 0f, S( Shape.MouthUpperUpRight ) - S( Shape.NoseSneerRight ) );
		S( Shape.MouthUpperDeepenLeft ) = MathF.Max( 0f, S( Shape.MouthUpperUpLeft ) - S( Shape.NoseSneerLeft ) );
		S( Shape.MouthUpperDeepenRight ) = MathF.Max( 0f, S( Shape.MouthUpperUpRight ) - S( Shape.NoseSneerRight ) );
		S( Shape.LipSuckUpperLeft ) = MathF.Min( 1f - MathF.Pow( S( Shape.MouthUpperLeft ), 1f / 6f ), S( Shape.LipSuckUpperLeft ) );
		S( Shape.LipSuckUpperRight ) = MathF.Min( 1f - MathF.Pow( S( Shape.MouthUpperRight ), 1f / 6f ), S( Shape.LipSuckUpperRight ) );
	}
}
