using Sandbox;
using System;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// A player's avatar, worn over the Sandbox's human body: the engine moves it with the body's bones, as it does clothes.
/// What is done here is the rest: the toggles, the mouth, the eyelids, and the hair and the tail that swing.
/// </summary>
public sealed class VrcAvatarView : Component
{
	const int MaxActive = 16;

	/// <summary>Further than this from the camera, nothing swings and the mouth is still.</summary>
	const float Near = 600f;

	public VrcAvatarModel Avatar;
	public SkinnedModelRenderer Body;

	SkinnedModelRenderer _renderer;
	readonly List<SkinnedModelRenderer> _hidden = new List<SkinnedModelRenderer>();
	float _listed = 10f;

	long _flips = -1;
	ulong[] _masks;
	ulong _all;
	float[] _weights;
	float[] _toggled;
	bool _changed = true;

	Voice _voice;
	float _blinkAt;
	float _blink;

	// What swings: where its end is and was, and where the bone is now
	Vector3[] _ends;
	Vector3[] _before;

	// The body's bone each hangs from: where it is now, and in the model at rest
	Transform[] _holds;
	Transform[] _roots;

	Transform[] _places;
	float _late;
	bool _settled;

	/// <summary>Puts it on. The avatar is ready.</summary>
	public void Wear( VrcAvatarModel avatar, SkinnedModelRenderer body )
	{
		Avatar = avatar;
		Body = body;
		_renderer = GameObject.AddComponent<SkinnedModelRenderer>();
		_renderer.Model = avatar.Model;
		_renderer.BoneMergeTarget = body;

		_weights = new float[avatar.MorphCount];
		_toggled = new float[avatar.MorphCount];
		_ends = new Vector3[avatar.SwingCount];
		_before = new Vector3[avatar.SwingCount];
		_places = new Transform[avatar.SwingCount];
		_holds = new Transform[avatar.SwingCount];
		_roots = new Transform[avatar.SwingCount];

		_masks = avatar.GroupMasks;
		foreach ( var mask in _masks ) _all |= mask;
		SetToggles( 0 );
	}

	/// <summary>Shows the avatar with these of its toggles pressed, one bit each.</summary>
	public void SetToggles( long flips )
	{
		if ( _flips == flips ) return;

		_flips = flips;
		_changed = true;
		Array.Clear( _toggled, 0, _toggled.Length );
		for ( var t = 0; t < Avatar.Toggles.Count && t < 64; t++ )
		{
			if ( ((flips >> t) & 1) == 0 ) continue;

			var toggle = Avatar.Toggles[t];
			for ( var m = 0; m < toggle.Morphs.Count; m++ )
			{
				var slot = toggle.Morphs[m];
				if ( slot >= 0 && slot < _toggled.Length ) _toggled[slot] += toggle.Changes[m];
			}
		}
	}

	ulong Hide()
	{
		ulong hidden = 0;
		for ( var g = 0; g < Avatar.Visible.Count; g++ )
		{
			if ( !Avatar.Visible[g] ) hidden |= _masks[g];
		}

		// What one shows, another may hide: hiding wins, as a coat is taken off under another
		for ( var pass = 0; pass < 2; pass++ )
		{
			for ( var t = 0; t < Avatar.Toggles.Count && t < 64; t++ )
			{
				if ( ((_flips >> t) & 1) == 0 ) continue;

				var changed = pass == 0 ? Avatar.Toggles[t].Shown : Avatar.Toggles[t].Hidden;
				foreach ( var group in changed )
				{
					if ( group < 0 || group >= _masks.Length ) continue;
					if ( pass == 0 ) hidden &= ~_masks[group];
					else hidden |= _masks[group];
				}
			}
		}

		return hidden;
	}

	protected override void OnPreRender()
	{
		if ( !_renderer.IsValid() || !Body.IsValid() ) return;

		HideBody( false );

		var model = _renderer.SceneModel;
		if ( !model.IsValid() ) return;

		model.MeshGroupMask = (model.MeshGroupMask | _all) & ~Hide();

		var camera = Scene.Camera;
		var near = camera.IsValid() && camera.WorldPosition.Distance( WorldPosition ) < Near;
		if ( near )
		{
			Speak();
			Swing( model );
		}
		else
		{
			_settled = false;
		}

		if ( _changed ) Shape();
	}

	/// <summary>The body and its clothes are not drawn, but they go on being posed.</summary>
	void HideBody( bool drawn )
	{
		_listed += Time.Delta;
		if ( _listed > 1f )
		{
			_listed = 0f;
			_hidden.Clear();
			_hidden.Add( Body );
			foreach ( var renderer in Body.GameObject.GetComponentsInChildren<SkinnedModelRenderer>() )
			{
				if ( renderer != Body && renderer != _renderer && renderer.BoneMergeTarget == Body ) _hidden.Add( renderer );
			}
		}

		foreach ( var renderer in _hidden )
		{
			if ( renderer.IsValid() && renderer.SceneObject.IsValid() ) renderer.SceneObject.RenderingEnabled = drawn;
		}
	}

	protected override void OnDestroy()
	{
		if ( !Body.IsValid() ) return;

		_listed = 0f;
		HideBody( true );
	}

	void Set( int slot, float weight )
	{
		if ( slot < 0 || slot >= _weights.Length || MathF.Abs( _weights[slot] - weight ) < 0.004f ) return;

		_weights[slot] = weight;
		_changed = true;
	}

	void Speak()
	{
		if ( Avatar.MorphCount == 0 ) return;

		if ( !_voice.IsValid() ) _voice = Body.GameObject.Parent.GetComponentInChildren<Voice>();

		var visemes = _voice.IsValid() && _voice.LastPlayed < 0.3f ? _voice.Visemes : null;
		for ( var v = 1; v < 15; v++ )
		{
			var slot = Avatar.Visemes[v];
			if ( slot < 0 ) continue;

			var wanted = visemes != null && v < visemes.Count ? (visemes[v] * 1.3f).Clamp( 0f, 1f ) : 0f;
			Set( slot, _weights[slot] + (wanted - _weights[slot]) * (Time.Delta * 18f).Clamp( 0f, 1f ) );
		}

		// The eyelids close in a tenth of a second, every few seconds
		if ( Time.Now > _blinkAt )
		{
			_blinkAt = Time.Now + Game.Random.Float( 2f, 6f );
			_blink = 0f;
		}

		_blink += Time.Delta;
		Set( Avatar.Blink, _blink < 0.08f ? _blink / 0.08f : _blink < 0.2f ? 1f - (_blink - 0.08f) / 0.12f : 0f );
	}

	/// <summary>Tells the materials which shapes are on. The shader looks them up in the avatar's table.</summary>
	void Shape()
	{
		_changed = false;
		for ( var m = 0; m < Avatar.MorphMaterials.Count; m++ )
		{
			var slots = new float[MaxActive];
			var weights = new float[MaxActive];
			var count = 0;
			foreach ( var slot in Avatar.MorphSlots[m] )
			{
				if ( slot < 0 || slot >= _weights.Length ) continue;

				var weight = _weights[slot] + _toggled[slot];
				if ( MathF.Abs( weight ) < 0.004f ) continue;

				var at = count;
				if ( count == MaxActive )
				{
					// No room left: the least one goes
					at = 0;
					for ( var i = 1; i < MaxActive; i++ )
					{
						if ( MathF.Abs( weights[i] ) < MathF.Abs( weights[at] ) ) at = i;
					}

					if ( MathF.Abs( weights[at] ) >= MathF.Abs( weight ) ) continue;
				}
				else
				{
					count++;
				}

				slots[at] = slot;
				weights[at] = weight;
			}

			var material = Avatar.MorphMaterials[m];
			for ( var i = 0; i < 4; i++ )
			{
				material.Set( "g_vMorphSlots" + i, new Vector4( slots[i * 4], slots[i * 4 + 1], slots[i * 4 + 2], slots[i * 4 + 3] ) );
				material.Set( "g_vMorphWeights" + i, new Vector4( weights[i * 4], weights[i * 4 + 1], weights[i * 4 + 2], weights[i * 4 + 3] ) );
			}
		}
	}

	/// <summary>
	/// Each bone's end is a weight on a string of fixed length: it keeps its speed, falls a little, and is pulled back to
	/// where the body holds it.
	/// </summary>
	void Swing( SceneModel model )
	{
		var count = Avatar.SwingCount;
		if ( count == 0 ) return;

		_late = MathF.Min( _late + Time.Delta, 0.05f );
		var steps = (int)(_late * 60f);
		_late -= steps / 60f;

		for ( var i = 0; i < count; i++ )
		{
			var parent = Avatar.SwingParent[i];
			var anchor = parent >= 0 ? _places[parent] : model.GetBoneWorldTransform( Avatar.SwingAnchor[i] );
			var at = anchor.PointToWorld( Avatar.SwingPlace[i] );
			var turn = anchor.Rotation * Avatar.SwingTurn[i];
			var arm = turn * Avatar.SwingTip[i] * anchor.Scale;
			var rest = at + arm;

			if ( !_settled || _ends[i].Distance( rest ) > 60f )
			{
				_ends[i] = rest;
				_before[i] = rest;
			}

			var length = arm.Length;
			var keep = 0.80f + 0.16f * Avatar.SwingSpring[i];
			var pull = 0.03f + 0.6f * Avatar.SwingPull[i];
			for ( var s = 0; s < steps; s++ )
			{
				var end = _ends[i];
				var next = end + (end - _before[i]) * keep + (rest - end) * pull;
				next.z -= Avatar.SwingGravity[i] * 0.4f;
				_before[i] = end;

				// No further than 70 degrees from rest, and as long as it was
				var way = (next - at).Normal;
				var straight = arm / length;
				var along = Vector3.Dot( way, straight );
				if ( along < 0.34f ) way = (straight * 0.34f + (way - straight * along).Normal * 0.94f).Normal;
				_ends[i] = at + way * length;
			}

			var bent = Rotation.FromToRotation( arm / length, (_ends[i] - at).Normal ) * turn;
			_places[i] = new Transform( at, bent, anchor.Scale );

			// The engine takes it about the body's bone it hangs from as the model was made, then moves both to the body's pose
			_holds[i] = parent >= 0 ? _holds[parent] : anchor;
			_roots[i] = parent >= 0 ? _roots[parent] : _renderer.Model.Bones.AllBones[Avatar.SwingAnchor[i]].LocalTransform;
			model.SetBoneOverride( Avatar.SwingBone[i], _roots[i].ToWorld( _holds[i].ToLocal( _places[i] ) ) );
		}

		_settled = true;
	}
}
