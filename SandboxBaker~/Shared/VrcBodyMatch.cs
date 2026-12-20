/// <summary>
/// Which bone of the player's body each bone of an avatar follows, and how it is turned against it: what
/// <see cref="VrcAvatarRig"/> poses an avatar with, and what the baker of the normal Sandbox's avatars fits one to the body with, for good.
/// </summary>
public sealed class VrcBodyMatch
{
	/// <summary>
	/// The body's bone for each of Unity's humanoid bones. Sides are written Left and Right in Unity, _L and _R here.
	/// </summary>
	static readonly Dictionary<string, string> BodyBones = new()
	{
		["Hips"] = "pelvis",
		["Spine"] = "spine_0",
		["Chest"] = "spine_1",
		["UpperChest"] = "spine_2",
		["Neck"] = "neck_0",
		["Head"] = "head",
		["Shoulder"] = "clavicle",
		["UpperArm"] = "arm_upper",
		["LowerArm"] = "arm_lower",
		["Hand"] = "hand",
		["UpperLeg"] = "leg_upper",
		["LowerLeg"] = "leg_lower",
		["Foot"] = "ankle",
		["Toes"] = "ball",
		["ThumbProximal"] = "finger_thumb_0",
		["ThumbIntermediate"] = "finger_thumb_1",
		["ThumbDistal"] = "finger_thumb_2",
		["IndexProximal"] = "finger_index_0",
		["IndexIntermediate"] = "finger_index_1",
		["IndexDistal"] = "finger_index_2",
		["MiddleProximal"] = "finger_middle_0",
		["MiddleIntermediate"] = "finger_middle_1",
		["MiddleDistal"] = "finger_middle_2",
		["RingProximal"] = "finger_ring_0",
		["RingIntermediate"] = "finger_ring_1",
		["RingDistal"] = "finger_ring_2",
		["LittleProximal"] = "finger_pinky_0",
		["LittleIntermediate"] = "finger_pinky_1",
		["LittleDistal"] = "finger_pinky_2",
	};

	/// <summary>
	/// The humanoid bone a limb bone points at. A bone that has one is matched by where it points, so the avatar's arm
	/// lies along the body's arm whatever pose either model was made in; the others turn by as much as the body's bone
	/// turned from its own rest pose.
	/// </summary>
	static readonly Dictionary<string, string> PointsAt = new()
	{
		["UpperArm"] = "LowerArm",
		["LowerArm"] = "Hand",
		["Hand"] = "MiddleProximal",
		["UpperLeg"] = "LowerLeg",
		["LowerLeg"] = "Foot",
		["Foot"] = "Toes",
		["ThumbProximal"] = "ThumbIntermediate",
		["ThumbIntermediate"] = "ThumbDistal",
		["IndexProximal"] = "IndexIntermediate",
		["IndexIntermediate"] = "IndexDistal",
		["MiddleProximal"] = "MiddleIntermediate",
		["MiddleIntermediate"] = "MiddleDistal",
		["RingProximal"] = "RingIntermediate",
		["RingIntermediate"] = "RingDistal",
		["LittleProximal"] = "LittleIntermediate",
		["LittleIntermediate"] = "LittleDistal",
	};

	/// <summary>The avatar's bone and the body's, for each of Unity's humanoid bones both have.</summary>
	public readonly Dictionary<string, int> AvatarOf = new();
	public readonly Dictionary<string, int> BodyOf = new();

	/// <summary>The body's bone each avatar bone follows, -1 for the bones only the avatar has.</summary>
	public readonly int[] Source;

	/// <summary>What turns the body bone's rotation into the avatar bone's.</summary>
	public readonly Rotation[] Offset;

	/// <summary>Where the eyes are at rest, and the avatar's size on the body: its eyes come to the height of the body's.</summary>
	public readonly Vector3 BodyEye;
	public readonly Vector3 AvatarEye;
	public readonly float Scale = 1f;

	public VrcBodyMatch( VrcAvatarBody avatar, Model bodyModel )
	{
		var definition = avatar.Info;
		var parents = avatar.Parents;
		var bindModel = avatar.Bind;
		var bodyBind = bodyModel.Bones.AllBones.Select( x => x.LocalTransform.WithScale( 1f ) ).ToArray();

		Source = Enumerable.Repeat( -1, avatar.BoneCount ).ToArray();
		Offset = new Rotation[avatar.BoneCount];

		// Which avatar bone follows which body bone
		var avatarOf = AvatarOf;
		var bodyOf = BodyOf;
		foreach ( var (humanoid, boneName) in definition.Bones )
		{
			var avatarBone = avatar.BoneIndex( boneName );
			if ( avatarBone < 0 ) continue;

			var side = humanoid.StartsWith( "Left" ) ? "_L" : humanoid.StartsWith( "Right" ) ? "_R" : "";
			var role = side.Length > 0 ? humanoid[(side == "_L" ? 4 : 5)..] : humanoid;
			if ( !BodyBones.TryGetValue( role, out var bodyName ) ) continue;

			// An avatar without an upper chest has one chest bone for the body's two
			if ( role == "Chest" && !definition.Bones.ContainsKey( "UpperChest" ) ) bodyName = "spine_2";

			var bodyBone = BoneIndex( bodyModel, bodyName + side );
			if ( bodyBone < 0 ) continue;

			avatarOf[humanoid] = avatarBone;
			bodyOf[humanoid] = bodyBone;
		}

		foreach ( var (humanoid, avatarBone) in avatarOf )
		{
			var bodyBone = bodyOf[humanoid];
			var prefix = humanoid.StartsWith( "Left" ) ? "Left" : humanoid.StartsWith( "Right" ) ? "Right" : "";
			var role = humanoid[prefix.Length..];

			Source[avatarBone] = bodyBone;
			Offset[avatarBone] = bodyBind[bodyBone].Rotation.Inverse * bindModel[avatarBone].Rotation;

			Vector3 avatarAim, bodyAim;
			if ( PointsAt.TryGetValue( role, out var next ) && avatarOf.TryGetValue( prefix + next, out var avatarNext ) )
			{
				avatarAim = bindModel[avatarNext].Position - bindModel[avatarBone].Position;
				bodyAim = bodyBind[bodyOf[prefix + next]].Position - bodyBind[bodyBone].Position;
			}
			else if ( role.EndsWith( "Distal" ) && parents[avatarBone] >= 0 && bodyModel.Bones.AllBones[bodyBone].Parent is { } bodyParent )
			{
				// A finger's last bone carries on the way the one before it points
				avatarAim = bindModel[avatarBone].Position - bindModel[parents[avatarBone]].Position;
				bodyAim = bodyBind[bodyBone].Position - bodyBind[bodyParent.Index].Position;
			}
			else
			{
				continue;
			}

			if ( avatarAim.Length < 0.01f || bodyAim.Length < 0.01f ) continue;

			// What keeps the bone from rolling about the way it points: the palm for a hand, up for feet and thumbs,
			// forward for the rest
			var avatarRoll = Vector3.Forward;
			var bodyRoll = Vector3.Forward;
			if ( role == "Foot" )
			{
				// Only which way it points: how steep a foot is at rest is the shoe's, a heel stays a heel
				avatarAim = avatarAim.WithZ( 0f );
				bodyAim = bodyAim.WithZ( 0f );
				avatarRoll = bodyRoll = Vector3.Up;
				if ( avatarAim.Length < 0.01f || bodyAim.Length < 0.01f ) continue;
			}
			else if ( role.StartsWith( "Thumb" ) )
			{
				avatarRoll = bodyRoll = Vector3.Up;
			}
			else if ( role == "Hand" && avatarOf.TryGetValue( prefix + "IndexProximal", out var avatarIndex ) && avatarOf.TryGetValue( prefix + "LittleProximal", out var avatarLittle ) )
			{
				avatarRoll = bindModel[avatarIndex].Position - bindModel[avatarLittle].Position;
				bodyRoll = bodyBind[bodyOf[prefix + "IndexProximal"]].Position - bodyBind[bodyOf[prefix + "LittleProximal"]].Position;
			}

			if ( !Frame( avatarAim, avatarRoll, out var avatarFrame ) || !Frame( bodyAim, bodyRoll, out var bodyFrame ) ) continue;

			Offset[avatarBone] = bodyBind[bodyBone].Rotation.Inverse * bodyFrame * avatarFrame.Inverse * bindModel[avatarBone].Rotation;
		}

		// The avatar's eyes come to where the body's are
		BodyEye = new Vector3( 3.5f, 0f, 64f );
		var eyeLeft = BoneIndex( bodyModel, "eye_L" );
		var eyeRight = BoneIndex( bodyModel, "eye_R" );
		if ( eyeLeft >= 0 && eyeRight >= 0 ) BodyEye = (bodyBind[eyeLeft].Position + bodyBind[eyeRight].Position) * 0.5f;

		AvatarEye = definition.ViewPosition;
		if ( AvatarEye.z < 1f && avatarOf.TryGetValue( "Head", out var head ) ) AvatarEye = bindModel[head].Position + new Vector3( 3f, 0f, 3f );
		if ( AvatarEye.z > 1f ) Scale = (BodyEye.z / AvatarEye.z).Clamp( 0.05f, 20f );
	}

	public static int BoneIndex( Model model, string name )
	{
		if ( string.IsNullOrEmpty( name ) ) return -1;
		return model.Bones.GetBone( name )?.Index ?? -1;
	}

	/// <summary>
	/// A rotation whose forward is the way a bone points, held about it by a second direction.
	/// </summary>
	public static bool Frame( Vector3 aim, Vector3 roll, out Rotation frame )
	{
		frame = Rotation.Identity;
		aim = aim.Normal;
		roll -= aim * Vector3.Dot( roll, aim );
		if ( roll.Length < 0.05f ) return false;

		frame = Rotation.LookAt( aim, roll.Normal );
		return true;
	}
}
