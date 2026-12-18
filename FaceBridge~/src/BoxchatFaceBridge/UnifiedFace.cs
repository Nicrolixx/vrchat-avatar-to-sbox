// The expression list and the parameter formulas follow VRCFaceTracking's Unified Expressions
// (https://github.com/benaclejames/VRCFaceTracking, Apache License 2.0, Copyright (c) benaclejames and contributors):
// VRCFaceTracking.Core/Params/Expressions/UnifiedExpressions.cs, UnifiedSimpleExpressions.cs and
// UnifiedExpressionsParameters.cs. Rewritten here, not copied; see THIRD-PARTY-NOTICES.md.

namespace Boxchat.FaceBridge;

/// <summary>
/// VRCFaceTracking's Unified Expressions, in its order: the order of the 88 shapes in VRChat's /tracking/face/v1 blob.
/// </summary>
public enum Shape
{
	EyeSquintRight, EyeSquintLeft, EyeWideRight, EyeWideLeft, BrowPinchRight, BrowPinchLeft,
	BrowLowererRight, BrowLowererLeft, BrowInnerUpRight, BrowInnerUpLeft, BrowOuterUpRight, BrowOuterUpLeft,
	NasalDilationRight, NasalDilationLeft, NasalConstrictRight, NasalConstrictLeft, CheekSquintRight, CheekSquintLeft,
	CheekPuffRight, CheekPuffLeft, CheekSuckRight, CheekSuckLeft, JawOpen, JawRight,
	JawLeft, JawForward, JawBackward, JawClench, JawMandibleRaise, MouthClosed,
	LipSuckUpperRight, LipSuckUpperLeft, LipSuckLowerRight, LipSuckLowerLeft, LipSuckCornerRight, LipSuckCornerLeft,
	LipFunnelUpperRight, LipFunnelUpperLeft, LipFunnelLowerRight, LipFunnelLowerLeft, LipPuckerUpperRight, LipPuckerUpperLeft,
	LipPuckerLowerRight, LipPuckerLowerLeft, MouthUpperUpRight, MouthUpperUpLeft, MouthUpperDeepenRight, MouthUpperDeepenLeft,
	NoseSneerRight, NoseSneerLeft, MouthLowerDownRight, MouthLowerDownLeft, MouthUpperRight, MouthUpperLeft,
	MouthLowerRight, MouthLowerLeft, MouthCornerPullRight, MouthCornerPullLeft, MouthCornerSlantRight, MouthCornerSlantLeft,
	MouthFrownRight, MouthFrownLeft, MouthStretchRight, MouthStretchLeft, MouthDimpleRight, MouthDimpleLeft,
	MouthRaiserUpper, MouthRaiserLower, MouthPressRight, MouthPressLeft, MouthTightenerRight, MouthTightenerLeft,
	TongueOut, TongueUp, TongueDown, TongueRight, TongueLeft, TongueRoll,
	TongueBendDown, TongueCurlUp, TongueSquish, TongueFlat, TongueTwistRight, TongueTwistLeft,
	SoftPalateClose, ThroatSwallow, NeckFlexRight, NeckFlexLeft,
	Count,
}

/// <summary>One eye: where it looks (a tangent, x right and y up) and how open it is.</summary>
public struct Eye
{
	public float X;
	public float Y;
	public float Openness;
}

/// <summary>
/// A face as a source that is not VRCFaceTracking sends it (Steam Link, VRChat's own OSC), turned into the avatar
/// parameters VRCFaceTracking would send for it, under the same names: an avatar and the game can't tell the difference.
/// </summary>
public sealed class UnifiedFace
{
	public readonly float[] Shapes = new float[(int)Shape.Count];
	public Eye Left = new() { Openness = 1f };
	public Eye Right = new() { Openness = 1f };

	/// <summary>Something tracks the eyes, the face.</summary>
	public bool EyesTracked;
	public bool FaceTracked;

	/// <summary>The face tracked until now: its parameters are sent once more, at rest.</summary>
	public bool FaceStopped;

	float this[Shape shape] => Shapes[(int)shape];

	// VRCFaceTracking's simplified expressions
	float BrowUpRight => this[Shape.BrowOuterUpRight] * .6f + this[Shape.BrowInnerUpRight] * .4f;
	float BrowUpLeft => this[Shape.BrowOuterUpLeft] * .6f + this[Shape.BrowInnerUpLeft] * .4f;
	float BrowDownRight => this[Shape.BrowLowererRight] * .75f + this[Shape.BrowPinchRight] * .25f;
	float BrowDownLeft => this[Shape.BrowLowererLeft] * .75f + this[Shape.BrowPinchLeft] * .25f;
	float MouthSmileRight => this[Shape.MouthCornerPullRight] * .8f + this[Shape.MouthCornerSlantRight] * .2f;
	float MouthSmileLeft => this[Shape.MouthCornerPullLeft] * .8f + this[Shape.MouthCornerSlantLeft] * .2f;
	float MouthSadRight => MathF.Max( this[Shape.MouthFrownRight], this[Shape.MouthStretchRight] );
	float MouthSadLeft => MathF.Max( this[Shape.MouthFrownLeft], this[Shape.MouthStretchLeft] );

	float Average( Shape a, Shape b ) => (this[a] + this[b]) * .5f;
	float Average( Shape a, Shape b, Shape c, Shape d ) => (this[a] + this[b] + this[c] + this[d]) * .25f;
	float Less( Shape a, Shape b ) => this[a] - this[b];

	/// <summary>
	/// Every parameter, by the name VRCFaceTracking gives it, without "/avatar/parameters/". Eye parameters only while
	/// the eyes are tracked, face parameters while the face is and once when it stops; the three switches always.
	/// </summary>
	public IEnumerable<(string Name, float Value, bool IsSwitch)> Parameters()
	{
		yield return ("EyeTrackingActive", EyesTracked ? 1f : 0f, true);
		yield return ("ExpressionTrackingActive", FaceTracked ? 1f : 0f, true);
		yield return ("LipTrackingActive", FaceTracked ? 1f : 0f, true);

		if ( EyesTracked )
		{
			foreach ( var parameter in EyeParameters() ) yield return (parameter.Name, parameter.Value, false);
		}

		// The face also when it stops, so that it is sent at rest once
		if ( FaceTracked || FaceStopped )
		{
			foreach ( var parameter in FaceParameters() ) yield return (parameter.Name, parameter.Value, false);
		}
	}

	IEnumerable<(string Name, float Value)> EyeParameters()
	{
		yield return ("v2/EyeX", (Left.X + Right.X) * .5f);
		yield return ("v2/EyeY", (Left.Y + Right.Y) * .5f);
		yield return ("v2/EyeLeftX", Left.X);
		yield return ("v2/EyeLeftY", Left.Y);
		yield return ("v2/EyeRightX", Right.X);
		yield return ("v2/EyeRightY", Right.Y);

		// No source here measures the pupils: the middle of the range, as VRCFaceTracking's Steam Link module does
		yield return ("v2/PupilDilation", .5f);
		yield return ("v2/PupilDiameterLeft", .5f);
		yield return ("v2/PupilDiameterRight", .5f);
		yield return ("v2/PupilDiameter", .5f);

		yield return ("v2/EyeOpenLeft", Left.Openness);
		yield return ("v2/EyeOpenRight", Right.Openness);
		yield return ("v2/EyeOpen", (Left.Openness + Right.Openness) * .5f);
		yield return ("v2/EyeClosedLeft", 1f - Left.Openness);
		yield return ("v2/EyeClosedRight", 1f - Right.Openness);
		yield return ("v2/EyeClosed", 1f - (Left.Openness + Right.Openness) * .5f);

		yield return ("v2/EyeWide", MathF.Max( this[Shape.EyeWideLeft], this[Shape.EyeWideRight] ));
		yield return ("v2/EyeLidLeft", Left.Openness * .75f + this[Shape.EyeWideLeft] * .25f);
		yield return ("v2/EyeLidRight", Right.Openness * .75f + this[Shape.EyeWideRight] * .25f);
		yield return ("v2/EyeLid", (Left.Openness + Right.Openness) * .5f * .75f + (this[Shape.EyeWideRight] + this[Shape.EyeWideLeft]) * .5f * .25f);
		yield return ("v2/EyeSquint", MathF.Max( this[Shape.EyeSquintLeft], this[Shape.EyeSquintRight] ));
		yield return ("v2/EyesSquint", MathF.Max( this[Shape.EyeSquintLeft], this[Shape.EyeSquintRight] ));
	}

	IEnumerable<(string Name, float Value)> FaceParameters()
	{
		for ( var i = 0; i < (int)Shape.Count; i++ ) yield return ("v2/" + (Shape)i, Shapes[i]);

		yield return ("v2/BrowUpRight", BrowUpRight);
		yield return ("v2/BrowUpLeft", BrowUpLeft);
		yield return ("v2/BrowDownRight", BrowDownRight);
		yield return ("v2/BrowDownLeft", BrowDownLeft);
		yield return ("v2/MouthSmileRight", MouthSmileRight);
		yield return ("v2/MouthSmileLeft", MouthSmileLeft);
		yield return ("v2/MouthSadRight", MouthSadRight);
		yield return ("v2/MouthSadLeft", MouthSadLeft);

		// Brows: -1 angry, +1 worried
		yield return ("v2/BrowUp", (BrowUpRight + BrowUpLeft) * .5f);
		yield return ("v2/BrowDown", (BrowDownRight + BrowDownLeft) * .5f);
		yield return ("v2/BrowInnerUp", Average( Shape.BrowInnerUpLeft, Shape.BrowInnerUpRight ));
		yield return ("v2/BrowOuterUp", Average( Shape.BrowOuterUpLeft, Shape.BrowOuterUpRight ));
		var browRight = MathF.Min( 1f, this[Shape.BrowInnerUpRight] * .5f + this[Shape.BrowOuterUpRight] * .5f ) - BrowDownRight;
		var browLeft = MathF.Min( 1f, this[Shape.BrowInnerUpLeft] * .5f + this[Shape.BrowOuterUpLeft] * .5f ) - BrowDownLeft;
		yield return ("v2/BrowExpressionRight", browRight);
		yield return ("v2/BrowExpressionLeft", browLeft);
		yield return ("v2/BrowExpression", (browRight + browLeft) * .5f);

		yield return ("v2/JawX", Less( Shape.JawRight, Shape.JawLeft ));
		yield return ("v2/JawZ", Less( Shape.JawForward, Shape.JawBackward ));

		yield return ("v2/CheekSquint", Average( Shape.CheekSquintLeft, Shape.CheekSquintRight ));
		yield return ("v2/CheekPuffSuckLeft", Less( Shape.CheekPuffLeft, Shape.CheekSuckLeft ));
		yield return ("v2/CheekPuffSuckRight", Less( Shape.CheekPuffRight, Shape.CheekSuckRight ));
		yield return ("v2/CheekPuffSuck", Average( Shape.CheekPuffRight, Shape.CheekPuffLeft ) - Average( Shape.CheekSuckRight, Shape.CheekSuckLeft ));
		yield return ("v2/CheekSuck", Average( Shape.CheekSuckLeft, Shape.CheekSuckRight ));

		yield return ("v2/MouthUpperX", Less( Shape.MouthUpperRight, Shape.MouthUpperLeft ));
		yield return ("v2/MouthLowerX", Less( Shape.MouthLowerRight, Shape.MouthLowerLeft ));
		yield return ("v2/MouthX", Average( Shape.MouthUpperRight, Shape.MouthLowerRight ) - Average( Shape.MouthUpperLeft, Shape.MouthLowerLeft ));

		yield return ("v2/LipSuckUpper", Average( Shape.LipSuckUpperRight, Shape.LipSuckUpperLeft ));
		yield return ("v2/LipSuckLower", Average( Shape.LipSuckLowerRight, Shape.LipSuckLowerLeft ));
		yield return ("v2/LipSuck", Average( Shape.LipSuckUpperRight, Shape.LipSuckUpperLeft, Shape.LipSuckLowerRight, Shape.LipSuckLowerLeft ));
		yield return ("v2/LipFunnelUpper", Average( Shape.LipFunnelUpperRight, Shape.LipFunnelUpperLeft ));
		yield return ("v2/LipFunnelLower", Average( Shape.LipFunnelLowerRight, Shape.LipFunnelLowerLeft ));
		yield return ("v2/LipFunnel", Average( Shape.LipFunnelUpperRight, Shape.LipFunnelUpperLeft, Shape.LipFunnelLowerRight, Shape.LipFunnelLowerLeft ));
		yield return ("v2/LipPuckerUpper", Average( Shape.LipPuckerUpperRight, Shape.LipPuckerUpperLeft ));
		yield return ("v2/LipPuckerLower", Average( Shape.LipPuckerLowerRight, Shape.LipPuckerLowerLeft ));
		yield return ("v2/LipPuckerRight", Average( Shape.LipPuckerUpperRight, Shape.LipPuckerLowerRight ));
		yield return ("v2/LipPuckerLeft", Average( Shape.LipPuckerUpperLeft, Shape.LipPuckerLowerLeft ));
		yield return ("v2/LipPucker", Average( Shape.LipPuckerUpperRight, Shape.LipPuckerUpperLeft, Shape.LipPuckerLowerRight, Shape.LipPuckerLowerLeft ));
		yield return ("v2/LipSuckFunnelUpper", Average( Shape.LipSuckUpperRight, Shape.LipSuckUpperLeft ) - Average( Shape.LipFunnelUpperRight, Shape.LipFunnelUpperLeft ));
		yield return ("v2/LipSuckFunnelLower", Average( Shape.LipSuckLowerRight, Shape.LipSuckLowerLeft ) - Average( Shape.LipFunnelLowerRight, Shape.LipFunnelLowerLeft ));
		yield return ("v2/LipSuckFunnelLowerLeft", Less( Shape.LipSuckLowerLeft, Shape.LipFunnelLowerLeft ));
		yield return ("v2/LipSuckFunnelLowerRight", Less( Shape.LipSuckLowerRight, Shape.LipFunnelLowerRight ));
		yield return ("v2/LipSuckFunnelUpperLeft", Less( Shape.LipSuckUpperLeft, Shape.LipFunnelUpperLeft ));
		yield return ("v2/LipSuckFunnelUpperRight", Less( Shape.LipSuckUpperRight, Shape.LipFunnelUpperRight ));

		yield return ("v2/MouthUpperUp", Average( Shape.MouthUpperUpRight, Shape.MouthUpperUpLeft ));
		yield return ("v2/MouthLowerDown", Average( Shape.MouthLowerDownRight, Shape.MouthLowerDownLeft ));
		yield return ("v2/MouthOpen", Average( Shape.MouthUpperUpRight, Shape.MouthUpperUpLeft, Shape.MouthLowerDownRight, Shape.MouthLowerDownLeft ));
		yield return ("v2/MouthStretch", Average( Shape.MouthStretchRight, Shape.MouthStretchLeft ));
		yield return ("v2/MouthTightener", Average( Shape.MouthTightenerRight, Shape.MouthTightenerLeft ));
		yield return ("v2/MouthPress", Average( Shape.MouthPressRight, Shape.MouthPressLeft ));
		yield return ("v2/MouthDimple", Average( Shape.MouthDimpleRight, Shape.MouthDimpleLeft ));
		yield return ("v2/NoseSneer", Average( Shape.NoseSneerRight, Shape.NoseSneerLeft ));
		yield return ("v2/MouthTightenerStretch", Average( Shape.MouthTightenerRight, Shape.MouthTightenerLeft ) - Average( Shape.MouthStretchRight, Shape.MouthStretchLeft ));
		yield return ("v2/MouthTightenerStretchLeft", Less( Shape.MouthTightenerLeft, Shape.MouthStretchLeft ));
		yield return ("v2/MouthTightenerStretchRight", Less( Shape.MouthTightenerRight, Shape.MouthStretchRight ));

		yield return ("v2/MouthCornerYLeft", Less( Shape.MouthCornerSlantLeft, Shape.MouthFrownLeft ));
		yield return ("v2/MouthCornerYRight", Less( Shape.MouthCornerSlantRight, Shape.MouthFrownRight ));
		yield return ("v2/MouthCornerY", (Less( Shape.MouthCornerSlantLeft, Shape.MouthFrownLeft ) + Less( Shape.MouthCornerSlantRight, Shape.MouthFrownRight )) * .5f);
		yield return ("v2/SmileFrownRight", MouthSmileRight - this[Shape.MouthFrownRight]);
		yield return ("v2/SmileFrownLeft", MouthSmileLeft - this[Shape.MouthFrownLeft]);
		yield return ("v2/SmileFrown", (MouthSmileRight + MouthSmileLeft - this[Shape.MouthFrownRight] - this[Shape.MouthFrownLeft]) * .5f);
		yield return ("v2/SmileSadRight", MouthSmileRight - MouthSadRight);
		yield return ("v2/SmileSadLeft", MouthSmileLeft - MouthSadLeft);
		yield return ("v2/SmileSad", (MouthSmileLeft + MouthSmileRight) * .5f - (MouthSadLeft + MouthSadRight) * .5f);

		yield return ("v2/TongueX", Less( Shape.TongueRight, Shape.TongueLeft ));
		yield return ("v2/TongueY", Less( Shape.TongueUp, Shape.TongueDown ));
		yield return ("v2/TongueArchY", Less( Shape.TongueCurlUp, Shape.TongueBendDown ));
		yield return ("v2/TongueShape", Less( Shape.TongueFlat, Shape.TongueSquish ));
	}
}
