using Sandbox;
using System;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// Where the headset and the controllers are and what is pressed on them, this frame. Places are in the play area's own
/// space. With <see cref="Pretend"/>, whoever tries this without a headset fills it in.
/// </summary>
public sealed class VrcVrDevices
{
	public bool Pretend;
	public Transform Head = new Transform( new Vector3( 0f, 0f, 64f ) );
	public Transform Left = new Transform( new Vector3( 10f, 10f, 40f ) );
	public Transform Right = new Transform( new Vector3( 10f, -10f, 40f ) );

	/// <summary>Where the right controller points, as something to aim with.</summary>
	public Transform Aim = new Transform( new Vector3( 10f, -10f, 40f ) );

	public Vector2 LeftStick;
	public Vector2 RightStick;
	public float LeftTrigger;
	public float RightTrigger;
	public float RightGrip;
	public bool LeftClick;
	public bool RightClick;
	public bool LeftA;
	public bool LeftB;
	public bool RightA;
	public bool RightB;

	/// <summary>False when there is no headset.</summary>
	public bool Read()
	{
		if ( Pretend ) return true;
		if ( !Game.IsRunningInVR || Input.VR == null ) return false;

		var vr = Input.VR;
		var left = vr.LeftHand;
		var right = vr.RightHand;
		var area = vr.Anchor;
		Head = area.ToLocal( vr.Head );
		Left = area.ToLocal( left.Transform );
		Right = area.ToLocal( right.Transform );
		Aim = area.ToLocal( right.AimTransform );

		LeftStick = left.Joystick.Value;
		RightStick = right.Joystick.Value;
		LeftTrigger = left.Trigger.Value;
		RightTrigger = right.Trigger.Value;
		RightGrip = right.Grip.Value;
		LeftClick = left.JoystickPress.IsPressed;
		RightClick = right.JoystickPress.IsPressed;
		LeftA = left.ButtonA.IsPressed;
		LeftB = left.ButtonB.IsPressed;
		RightA = right.ButtonA.IsPressed;
		RightB = right.ButtonB.IsPressed;
		return true;
	}
}

/// <summary>
/// A small VR for the normal Sandbox, which has none: our player sees from the headset, walks with the sticks and has hands,
/// and the others see where the head and the hands are. It does nothing for who plays on a screen.
///
/// Sandbox's weapons and tools shoot from the player's eyes, along them. So the eyes are turned to what the right hand
/// points at, and the head, for everyone, is turned to where the headset looks: <see cref="VrcVrBody"/>.
/// </summary>
public sealed class VrcVr : GameObjectSystem
{
	const float SnapAngle = 45f;
	const float SendEvery = 0.05f;
	const int Numbers = 26;

	/// <summary>How far from the player a head or a hand can be. A message that says more is thrown away.</summary>
	const float Reach = 150f;

	public readonly VrcVrDevices Devices = new VrcVrDevices();
	readonly Dictionary<Guid, VrcVrBody> _bodies = new Dictionary<Guid, VrcVrBody>();

	bool _on;
	Player _player;
	VrcVrBody _own;

	// The play area in the world, and where the player was when it was last put under them
	Vector3 _place;
	float _yaw;
	Vector3 _last;
	bool _sat;
	Transform _seat;

	Transform _head;
	Vector3 _target;
	float _eyes;
	bool _turned;
	bool _switched;
	float _low;
	bool _fired;
	float _sent;
	LineRenderer _line;

	readonly HashSet<string> _down = new HashSet<string>();
	readonly HashSet<string> _fixedDown = new HashSet<string>();

	static VrcVr Current() { return Game.ActiveScene.IsValid() ? Game.ActiveScene.GetSystem<VrcVr>() : null; }

	public VrcVr( Scene scene ) : base( scene )
	{
		Listen( GameObjectSystem.Stage.StartUpdate, -100, Press, "VrcVrInput" );
		Listen( GameObjectSystem.Stage.StartFixedUpdate, -100, PressFixed, "VrcVrFixedInput" );

		// Once the player is where they are drawn this frame, and before anything asks where they look
		Listen( GameObjectSystem.Stage.Interpolation, 100, Place, "VrcVrPlace" );

		// Once the player's body was animated like anyone's, and before its bones are worked out
		Listen( GameObjectSystem.Stage.UpdateBones, -100, Pose, "VrcVrPose" );
	}

	Transform Area() { return new Transform( _place, Rotation.FromYaw( _yaw ) ); }

	// ----------------------------------------------------------------------------------------------------------------
	// The buttons

	void Press()
	{
		if ( Scene.IsEditor || Game.ActiveScene != Scene ) return;

		var was = _on;
		_on = Devices.Read();
		if ( !_on )
		{
			if ( was ) Stop();
			return;
		}

		var seated = _player.IsValid() && _player.IsSeated;
		var left = Devices.LeftStick;
		var right = Devices.RightStick;
		_fired = _fired ? Devices.RightTrigger > 0.4f : Devices.RightTrigger > 0.6f;

		// What turns the view with the mouse has nothing to turn here
		Input.AnalogLook = default;
		Walk();

		Set( "attack1", _fired );
		Set( "attack2", Devices.RightB );
		Set( "Reload", Devices.RightA );
		Set( "Use", Devices.RightGrip > 0.6f );
		Set( "Jump", right.y > 0.7f && MathF.Abs( right.x ) < 0.5f );
		Set( "Duck", !seated && ((right.y < -0.7f && MathF.Abs( right.x ) < 0.5f) || Crouches()) );
		Set( "Run", Devices.LeftClick && !Devices.RightClick && !seated );
		Set( "Noclip", Devices.LeftClick && Devices.RightClick );
		Set( "Voice", Devices.LeftB );
		Set( "Undo", Devices.LeftTrigger > 0.6f && !seated );

		// A seat is driven with the keys
		Set( "Forward", seated && left.y > 0.4f );
		Set( "Backward", seated && left.y < -0.4f );
		Set( "Left", seated && left.x < -0.4f );
		Set( "Right", seated && left.x > 0.4f );

		// What the controllers press as if they were a gamepad. The menus are on the screen, for the keyboard and the mouse
		Set( "SlotNext", false );
		Set( "SlotPrev", false );
		Set( "View", false );
		if ( Input.UsingController )
		{
			Set( "SpawnMenu", false );
			Set( "InspectMenu", false );
		}

		if ( Devices.LeftA && !_switched ) NextWeapon();
		_switched = Devices.LeftA;

		if ( MathF.Abs( right.x ) > 0.7f )
		{
			if ( !_turned ) Turn( right.x > 0f ? -SnapAngle : SnapAngle );
			_turned = true;
		}
		else if ( MathF.Abs( right.x ) < 0.3f )
		{
			_turned = false;
		}
	}

	/// <summary>An action is down or up, and was what it was the frame before: else it would be pressed anew every frame.</summary>
	void Set( string action, bool down )
	{
		Input.SetLastAction( action, _down.Contains( action ) );
		Input.SetAction( action, down );
		if ( down ) _down.Add( action );
		else _down.Remove( action );
	}

	/// <summary>The fixed update has its own idea of what is pressed.</summary>
	void PressFixed()
	{
		if ( !_on || Game.ActiveScene != Scene ) return;

		Walk();
		foreach ( var action in _down )
		{
			Input.SetLastAction( action, _fixedDown.Contains( action ) );
			Input.SetAction( action, true );
		}

		foreach ( var action in _fixedDown )
		{
			if ( _down.Contains( action ) ) continue;
			Input.SetLastAction( action, true );
			Input.SetAction( action, false );
		}

		_fixedDown.Clear();
		foreach ( var action in _down ) _fixedDown.Add( action );
	}

	/// <summary>The stick walks where the head looks. The game walks where the eyes look: these are on the hand's target.</summary>
	void Walk()
	{
		var stick = Devices.LeftStick;
		if ( stick.Length < 0.15f || !_player.IsValid() || _player.IsSeated )
		{
			Input.AnalogMove = default;
			return;
		}

		var way = Rotation.FromYaw( _yaw + Devices.Head.Rotation.Yaw() - _player.Controller.EyeAngles.yaw );
		Input.AnalogMove = way * new Vector3( stick.y, -stick.x, 0f );
	}

	/// <summary>The game's own list of weapons is on the screen, and waits for a click.</summary>
	void NextWeapon()
	{
		var inventory = _player.IsValid() ? _player.GetComponent<PlayerInventory>() : null;
		if ( !inventory.IsValid() ) return;

		var weapons = inventory.Weapons.Where( x => x == inventory.ActiveWeapon || inventory.CanSwitchTo( x ) ).ToList();
		if ( weapons.Count > 0 ) inventory.SwitchWeapon( weapons[(weapons.IndexOf( inventory.ActiveWeapon ) + 1) % weapons.Count] );
	}

	/// <summary>The player's own knees are bent.</summary>
	bool Crouches() { return _own.IsValid() && _own.Standing > 0f && Devices.Head.Position.z < _own.Standing * 0.65f; }

	void Turn( float degrees )
	{
		// About the head, which stays where it is
		var head = Area().PointToWorld( Devices.Head.Position );
		_yaw += degrees;
		_place = head - Rotation.FromYaw( _yaw ) * Devices.Head.Position;
	}

	// ----------------------------------------------------------------------------------------------------------------
	// Our own player

	void Place()
	{
		if ( !_on || Game.ActiveScene != Scene ) return;

		var player = Scene.GetAllComponents<Player>().FirstOrDefault( x => !x.IsProxy );
		if ( player != _player )
		{
			_player = player;
			_own = null;
			if ( player.IsValid() && player.Controller.IsValid() )
			{
				_yaw = player.Controller.EyeAngles.yaw - Devices.Head.Rotation.Yaw();
				_place = player.WorldPosition - (Rotation.FromYaw( _yaw ) * Devices.Head.Position).WithZ( 0f );
				_last = player.WorldPosition;
				_eyes = player.Controller.EyeDistanceFromTop;
				_sat = false;
			}
		}

		if ( !_player.IsValid() || !_player.Controller.IsValid() )
		{
			Watch();
			return;
		}

		var controller = _player.Controller;
		controller.UseCameraControls = false;
		controller.ThirdPerson = false;
		Follow( controller );
		SetAnchor();

		_head = Area().ToWorld( Devices.Head );
		Aim( controller );

		var height = _head.Position.z - _player.WorldPosition.z;
		controller.EyeDistanceFromTop = (controller.CurrentHeight - height).Clamp( -32f, controller.CurrentHeight - 8f );
	}

	/// <summary>Nobody to be: the head is where the game has its camera.</summary>
	void Watch()
	{
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;

		_place = camera.WorldPosition - Rotation.FromYaw( _yaw ) * Devices.Head.Position;
		SetAnchor();
		_head = Area().ToWorld( Devices.Head );
		if ( _line.IsValid() ) _line.GameObject.Enabled = false;
	}

	void SetAnchor()
	{
		if ( !Devices.Pretend ) Input.VR.Anchor = Area();
	}

	/// <summary>
	/// The play area goes with the player. Walking in the room moves the player, up to the walls: those push the room back.
	/// </summary>
	void Follow( PlayerController controller )
	{
		var at = _player.WorldPosition;
		var turn = Rotation.FromYaw( _yaw );
		if ( _player.IsSeated )
		{
			// The seat carries the room. Their head starts where the seat has its eyes, and again when they ask for it
			var seat = _player.WorldTransform.WithScale( 1f );
			if ( !_sat || Devices.LeftClick )
			{
				_yaw = seat.Rotation.Yaw() - Devices.Head.Rotation.Yaw();
				_place = _player.EyeTransform.Position - Rotation.FromYaw( _yaw ) * Devices.Head.Position;
			}
			else
			{
				_yaw += MathX.DeltaDegrees( _seat.Rotation.Yaw(), seat.Rotation.Yaw() );
				_place = at + Rotation.FromYaw( MathX.DeltaDegrees( _seat.Rotation.Yaw(), seat.Rotation.Yaw() ) ) * (_place - _last);
			}

			_sat = true;
			_seat = seat;
			_last = at;
			_low = 0f;
			return;
		}

		// Back on their feet, under their head
		if ( _sat ) _place = (at - turn * Devices.Head.Position).WithZ( at.z );
		else _place += at - _last;
		_sat = false;
		var step = (_place + turn * Devices.Head.Position - at).WithZ( 0f );
		if ( step.Length > 0.1f )
		{
			var to = at + step;
			if ( !_player.IsNoclipping )
			{
				var hit = controller.TraceBody( at, to, 1f, 0.9f );
				to = hit.StartedSolid ? at : hit.EndPosition;
			}

			_player.WorldPosition = to;
			_place -= step - (to - at);
			at = to;
		}

		// Crouched with the stick, the eyes go down: the player's own knees are still straight
		var over = controller.IsDucking && !Crouches() ? MathF.Max( Devices.Head.Position.z - (controller.CurrentHeight - 4f), 0f ) : 0f;
		_low = MathX.Lerp( _low, over, (Time.Delta * 12f).Clamp( 0f, 1f ) );
		_place.z = at.z - _low;
		_last = at;
	}

	/// <summary>Turns the player's eyes to what the hand points at, and shows it.</summary>
	void Aim( PlayerController controller )
	{
		var hand = Area().ToWorld( Devices.Aim );
		var way = hand.Rotation.Forward;
		var hit = Scene.Trace.Ray( hand.Position, hand.Position + way * 8000f ).IgnoreGameObjectHierarchy( _player.GameObject ).WithoutTags( "trigger" ).Run();
		_target = hit.EndPosition;

		// Something under the nose would turn them anywhere
		var eyes = _target - _head.Position;
		if ( eyes.Length < 30f || Vector3.Dot( eyes.Normal, way ) < 0.5f ) eyes = way;
		controller.EyeAngles = Rotation.LookAt( eyes ).Angles().WithRoll( 0f );

		if ( !_line.IsValid() )
		{
			var line = new GameObject( true, "VRChat VR line" );
			line.Flags = GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			_line = line.AddComponent<LineRenderer>();
			_line.UseVectorPoints = true;
			_line.Width = 0.15f;
			_line.Color = new Color( 0.4f, 0.8f, 1f, 0.5f );
			_line.Opaque = false;
			_line.CastShadows = false;
		}

		var shown = !_player.IsSeated;
		if ( _line.GameObject.Enabled != shown ) _line.GameObject.Enabled = shown;
		var points = new List<Vector3>();
		points.Add( hand.Position + way * 4f );
		points.Add( _target );
		_line.VectorPoints = points;
	}

	void Stop()
	{
		foreach ( var action in _down )
		{
			Input.SetAction( action, false );
		}

		_down.Clear();
		_fixedDown.Clear();
		if ( _line.IsValid() ) _line.GameObject.Destroy();
		if ( _own.IsValid() ) _own.GameObject.Destroy();
		if ( _player.IsValid() && _player.Controller.IsValid() )
		{
			_player.Controller.UseCameraControls = true;
			_player.Controller.EyeDistanceFromTop = _eyes;
		}

		_player = null;
		_own = null;
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The bodies

	void Pose()
	{
		if ( Scene.IsEditor || Game.ActiveScene != Scene ) return;

		if ( _on )
		{
			if ( _player.IsValid() && _player.Controller.IsValid() && _player.Controller.Renderer.IsValid() )
			{
				if ( !_own.IsValid() )
				{
					_own = VrcVrBody.Of( _player );
					_own.IsOwn = true;
				}

				var root = _player.WorldTransform;
				var area = Area();
				_own.Set( root.ToLocal( _head ), root.ToLocal( area.ToWorld( Devices.Left ) ), root.ToLocal( area.ToWorld( Devices.Right ) ), area.ToWorld( Devices.Aim ).Rotation );
				_own.Measure( Devices.Head.Position.z );
				_own.Pose();
				Send();
			}

			// The game composes its view from where the camera is: this is the last word on it
			var camera = Scene.Camera;
			if ( camera.IsValid() )
			{
				camera.WorldPosition = _head.Position;
				camera.WorldRotation = _head.Rotation;
				if ( !Devices.Pretend ) camera.TargetEye = StereoTargetEye.Both;
			}
		}

		if ( _bodies.Count == 0 ) return;

		foreach ( var id in _bodies.Keys.ToList() )
		{
			var body = _bodies[id];
			if ( body.IsValid() && RealTime.Now - body.Heard < 2f )
			{
				body.Pose();
				continue;
			}

			// They left, died, or went on without their headset
			if ( body.IsValid() ) body.GameObject.Destroy();
			_bodies.Remove( id );
		}
	}

	void Send()
	{
		if ( RealTime.Now - _sent < SendEvery || Connection.All.Count < 2 ) return;

		_sent = RealTime.Now;
		Tell( _own.Pack() );
	}

	/// <summary>Where someone's head and hands are, about their player: twenty times a second, and it may get lost.</summary>
	[Rpc.Broadcast( NetFlags.Unreliable )]
	static void Tell( float[] numbers )
	{
		var caller = Rpc.Caller;
		if ( caller == null || (Connection.Local != null && caller.Id == Connection.Local.Id) || Current() == null ) return;
		Current().Told( caller.Id, numbers );
	}

	void Told( Guid from, float[] numbers )
	{
		if ( numbers == null || numbers.Length != Numbers ) return;
		foreach ( var number in numbers )
		{
			if ( !float.IsFinite( number ) || MathF.Abs( number ) > Reach ) return;
		}

		VrcVrBody body;
		if ( !_bodies.TryGetValue( from, out body ) || !body.IsValid() )
		{
			var player = Scene.GetAllComponents<Player>().FirstOrDefault( x => x.Network.OwnerId == from );
			if ( player == null || !player.Controller.IsValid() || !player.Controller.Renderer.IsValid() ) return;

			body = VrcVrBody.Of( player );
			_bodies[from] = body;
		}

		body.Unpack( numbers );
	}
}

/// <summary>
/// The body of a player in VR, on every screen: turned and placed under the head, with the hands where the controllers are.
/// The engine's own animation does the arms.
/// </summary>
public sealed class VrcVrBody : Component
{
	/// <summary>Where the eyes of Sandbox's human are, standing.</summary>
	const float ModelEyes = 63.7f;

	/// <summary>Our own: its head would be in front of our eyes.</summary>
	public bool IsOwn;

	public float Heard;

	/// <summary>The highest the headset was held still: how tall the player is.</summary>
	public float Standing;

	Player _player;
	SkinnedModelRenderer _body;

	// About the player. Those of the others go to what was last heard
	Transform _head;
	Transform _left;
	Transform _right;
	Rotation _aim = Rotation.Identity;
	Transform _headHeard;
	Transform _leftHeard;
	Transform _rightHeard;
	Rotation _aimHeard = Rotation.Identity;
	bool _known;

	float _scale = 1f;
	float _height;
	float _yaw;
	bool _turned;
	bool _turning;
	float _off;
	Vector3 _headPlace;
	bool _measured;
	float _duck;

	BoneCollection.Bone _headBone;
	GameObject _held;
	Transform _heldPlace;
	bool _asked;
	Rotation _leftAsked;
	Rotation _rightAsked;
	Rotation _leftBend = Rotation.Identity;
	Rotation _rightBend = Rotation.Identity;

	public static VrcVrBody Of( Player player )
	{
		var made = new GameObject( player.GameObject, true, "VRChat VR" );
		made.Flags = GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		var body = made.AddComponent<VrcVrBody>();
		body._player = player;
		body._body = player.Controller.Renderer;
		return body;
	}

	public void Set( Transform head, Transform left, Transform right, Rotation aim )
	{
		_head = head;
		_left = left;
		_right = right;
		_aim = aim;
	}

	/// <summary>Takes how tall the player is from the headset: not from one on a desk, nor one that is being put on.</summary>
	public void Measure( float height )
	{
		var speed = MathF.Abs( height - _height ) / MathF.Max( Time.Delta, 0.001f );
		_height = height;
		if ( height > 30f && height < 80f && speed < 10f ) Standing = MathF.Max( Standing, height );
		if ( Standing > 0f ) _scale = (Standing / ModelEyes).Clamp( 0.6f, 1.2f );
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The messages

	static void Put( float[] to, int at, Transform from )
	{
		to[at] = from.Position.x;
		to[at + 1] = from.Position.y;
		to[at + 2] = from.Position.z;
		Put( to, at + 3, from.Rotation );
	}

	static void Put( float[] to, int at, Rotation from )
	{
		to[at] = from.x;
		to[at + 1] = from.y;
		to[at + 2] = from.z;
		to[at + 3] = from.w;
	}

	public float[] Pack()
	{
		var numbers = new float[26];
		Put( numbers, 0, _head );
		Put( numbers, 7, _left );
		Put( numbers, 14, _right );
		Put( numbers, 21, _aim );
		numbers[25] = _scale;
		return numbers;
	}

	static Rotation Turn( float[] from, int at )
	{
		var turn = new Rotation( from[at], from[at + 1], from[at + 2], from[at + 3] );
		var length = turn.x * turn.x + turn.y * turn.y + turn.z * turn.z + turn.w * turn.w;
		return length > 0.5f && length < 2f ? turn.Normal : Rotation.Identity;
	}

	static Transform Get( float[] from, int at ) { return new Transform( new Vector3( from[at], from[at + 1], from[at + 2] ), Turn( from, at + 3 ) ); }

	/// <summary>The numbers are known to be numbers, and within reach.</summary>
	public void Unpack( float[] numbers )
	{
		Heard = RealTime.Now;
		_headHeard = Get( numbers, 0 );
		_leftHeard = Get( numbers, 7 );
		_rightHeard = Get( numbers, 14 );
		_aimHeard = Turn( numbers, 21 );
		_scale = numbers[25].Clamp( 0.6f, 1.2f );
		if ( _known ) return;

		_known = true;
		Set( _headHeard, _leftHeard, _rightHeard, _aimHeard );
	}

	static Transform Near( Transform from, Transform to, float part )
	{
		return new Transform( Vector3.Lerp( from.Position, to.Position, part ), Rotation.Slerp( from.Rotation, to.Rotation, part ) );
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The pose

	public void Pose()
	{
		if ( !_body.IsValid() || !_player.IsValid() ) return;

		if ( !IsOwn )
		{
			var part = 1f - MathF.Exp( -Time.Delta * 18f );
			Set( Near( _head, _headHeard, part ), Near( _left, _leftHeard, part ), Near( _right, _rightHeard, part ), Rotation.Slerp( _aim, _aimHeard, part ) );
		}

		var root = _player.WorldTransform;
		var head = root.ToWorld( _head );
		var left = root.ToWorld( _left );
		var right = root.ToWorld( _right );
		_body.LocalScale = _scale;

		// What is held is put in the hand: a pose for it would only pull the arms away
		_body.Animation.Parameters.TrySet( "holdtype", "none" );

		if ( _player.IsSeated )
		{
			// A seat has its own pose
			_turned = false;
			_measured = false;
			_duck = 0f;
		}
		else
		{
			Face( head, left, right );
			if ( _measured )
			{
				var turn = _body.WorldRotation;
				var place = head.Position - turn.Forward * 3f * _scale - turn * (_headPlace * _scale);
				_body.WorldPosition = place.WithZ( _body.WorldPosition.z );
			}

			_body.Animation.Parameters.TrySet( "duck", MathF.Max( _player.Controller.IsDucking ? 1f : 0f, _duck ) );
		}

		// Last, as the engine takes them from where the body is now. The numbers are where a hand is around its controller
		_leftAsked = SetHand( "ik.hand_left", "clavicle_L", Hand( left, new Angles( 32.81f, 11.77f, 101.70f ), new Vector3( -4.04f, 0.97f, 1.56f ) ), _leftBend );
		_rightAsked = SetHand( "ik.hand_right", "clavicle_R", Hand( right, new Angles( 32.81f, -11.75f, 78.30f ), new Vector3( -4.04f, -0.97f, 1.56f ) ), _rightBend );
		_asked = true;
	}

	/// <summary>
	/// The body's graph puts the hand on its target, and then turns the collarbone a little more, which takes the hand
	/// away: by 20 degrees on the right side of Sandbox's human. So the target is turned back by what was seen to be added.
	/// </summary>
	Rotation SetHand( string ik, string shoulder, Transform place, Rotation bend )
	{
		var wanted = _body.WorldTransform.ToLocal( place );
		Transform pivot;
		if ( _body.TryGetBoneTransform( shoulder, out pivot ) )
		{
			var about = _body.WorldTransform.PointToLocal( pivot.Position );
			wanted.Position = about + bend.Inverse * (wanted.Position - about);
			wanted.Rotation = bend.Inverse * wanted.Rotation;
		}

		_body.Animation.Parameters.TrySet( ik, wanted );
		_body.Animation.Parameters.TrySet( ik + ".enabled", true );
		return wanted.Rotation;
	}

	/// <summary>How much the hand was turned from where it was asked for.</summary>
	Rotation Bend( string hand, Rotation asked, Rotation bend )
	{
		Transform bone;
		if ( !_body.TryGetBoneTransform( hand, out bone ) ) return bend;

		var seen = _body.WorldRotation.Inverse * bone.Rotation * asked.Inverse;
		return seen.Angle() > 45f ? bend : Rotation.Slerp( bend, seen, (Time.Delta * 8f).Clamp( 0f, 1f ) );
	}

	Transform Hand( Transform grip, Angles turn, Vector3 place )
	{
		return new Transform( grip.Position + grip.Rotation * place * _scale, grip.Rotation * turn.ToRotation() );
	}

	/// <summary>
	/// The body stays as it is while the head looks around, and follows when it or the hands go far, or the player walks.
	/// </summary>
	void Face( Transform head, Transform left, Transform right )
	{
		var wanted = head.Rotation.Yaw();
		if ( !_turned )
		{
			_turned = true;
			_yaw = wanted;
		}

		var difference = MathX.DeltaDegrees( _yaw, wanted );
		var walks = _player.Controller.Velocity.WithZ( 0f ).Length > 30f;
		_off = MathF.Abs( difference ) < 8f ? 0f : _off + Time.Delta;

		var reach = ((left.Position + right.Position) * 0.5f - head.Position).WithZ( 0f );
		var hands = reach.Length > 12f * _scale && MathF.Abs( MathX.DeltaDegrees( _yaw, Rotation.LookAt( reach ).Yaw() ) ) > 30f;
		if ( MathF.Abs( difference ) > 30f || hands || walks || _off > 0.5f ) _turning = true;
		else if ( MathF.Abs( difference ) < 3f ) _turning = false;

		// Looking at one's feet, a head's yaw says little
		var step = _turning && (walks || head.Rotation.Forward.z > -0.75f) ? difference * (Time.Delta * 12f).Clamp( 0f, 1f ) : 0f;
		_yaw += step;
		_body.WorldRotation = Rotation.FromYaw( _yaw );
		_body.Animation.Parameters.TrySet( "move_rotationspeed", step / MathF.Max( Time.Delta, 0.001f ) );

		var look = (_body.WorldRotation.Inverse * head.Rotation).Angles();
		_body.Animation.Parameters.TrySet( "aim_head_yaw", look.yaw );
		_body.Animation.Parameters.TrySet( "aim_head_pitch", look.pitch );
		_body.Animation.Parameters.TrySet( "aim_body_yaw", 0f );
		_body.Animation.Parameters.TrySet( "aim_body_pitch", 0f );
	}

	/// <summary>The bones are worked out: where the head came is for the next frame, and the rest is put in its place.</summary>
	protected override void OnPreRender()
	{
		if ( !_body.IsValid() || !_player.IsValid() ) return;

		var root = _player.WorldTransform;
		var bone = HeadBone();
		if ( !_player.IsSeated )
		{
			// Softly, or a twitch of the animation would shake the whole body
			var place = _body.WorldTransform.PointToLocal( bone.Position ).WithZ( 0f );
			_headPlace = _measured ? Vector3.Lerp( _headPlace, place, (Time.Delta * 10f).Clamp( 0f, 1f ) ) : place;
			_measured = true;

			// The knees bend until the head is as low as the headset
			var above = bone.Position.z - root.PointToWorld( _head.Position ).z;
			_duck = (_duck + above / (25f * _scale) * (Time.Delta * 6f).Clamp( 0f, 1f )).Clamp( 0f, 1f );
		}

		if ( _asked )
		{
			_leftBend = Bend( "hand_L", _leftAsked, _leftBend );
			_rightBend = Bend( "hand_R", _rightAsked, _rightBend );
		}

		if ( IsOwn ) HideHead( bone );
		Hold( root );
	}

	/// <summary>The weapon is in the hand and points where it aims. The one in front of the eyes is for screens.</summary>
	void Hold( Transform root )
	{
		if ( IsOwn && Scene.Camera.IsValid() ) Scene.Camera.RenderExcludeTags.Add( "firstperson" );

		var inventory = _player.GetComponent<PlayerInventory>();
		var weapon = inventory.IsValid() ? inventory.ActiveWeapon : null;
		if ( !weapon.IsValid() || !weapon.WorldModel.IsValid() ) return;

		if ( _held != weapon.WorldModel )
		{
			_held = weapon.WorldModel;
			_heldPlace = _held.LocalTransform;
		}

		weapon.WorldModel.WorldTransform = new Transform( root.PointToWorld( _right.Position ), _aim );
	}

	/// <summary>Where the head's bone is, from the neck's: our own head stays where it was last hidden.</summary>
	Transform HeadBone()
	{
		if ( _headBone == null && _body.Model != null ) _headBone = _body.Model.Bones.GetBone( "head" );

		Transform neck;
		if ( _headBone == null || _headBone.Parent == null || !_body.TryGetBoneTransform( _headBone.Parent.Name, out neck ) ) return _player.WorldTransform.ToWorld( _head );

		return neck.ToWorld( _headBone.Parent.LocalTransform.ToLocal( _headBone.LocalTransform ) );
	}

	/// <summary>
	/// Our own head, and what is on it, is drawn for the others only. The clothes and the avatar take their bones from the
	/// body's: it is enough to make the body's head tiny, and only its model on this screen knows.
	/// </summary>
	void HideHead( Transform head )
	{
		var model = _body.SceneModel;
		if ( model.IsValid() && _headBone != null ) model.SetBoneOverride( _headBone.Index, model.Transform.ToLocal( head ).WithScale( 0.001f ) );
	}

	protected override void OnDestroy()
	{
		if ( _held.IsValid() ) _held.LocalTransform = _heldPlace;
		if ( !_body.IsValid() ) return;

		_body.Animation.Parameters.TrySet( "ik.hand_left.enabled", false );
		_body.Animation.Parameters.TrySet( "ik.hand_right.enabled", false );
		_body.LocalScale = 1f;
		_body.LocalPosition = Vector3.Zero;
		if ( IsOwn && _body.SceneModel.IsValid() ) _body.SceneModel.ClearBoneOverrides();
	}
}
