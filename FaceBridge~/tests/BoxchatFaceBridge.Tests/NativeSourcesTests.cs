using System.Globalization;
using Boxchat.FaceBridge;
using Xunit;

public class NativeSourcesTests
{
	static Dictionary<string, float> Read( FaceValues values )
	{
		long since = 0;
		var read = new Dictionary<string, float>();
		foreach ( var line in values.Changes( ref since )!.Split( '\n', StringSplitOptions.RemoveEmptyEntries ).Skip( 1 ) )
		{
			var parts = line.Split( '\t' );
			read[parts[0]] = float.Parse( parts[1], CultureInfo.InvariantCulture );
		}

		return read;
	}

	static void Take( NativeSources native, long now, byte[] packet ) =>
		Osc.Read( packet, message => Assert.True( native.Take( message, now ) ) );

	[Fact]
	public void TurnsSteamLinkIntoVrcftParameters()
	{
		var native = new NativeSources();
		var values = new FaceValues();

		// Looking right and up, in OpenXR's space where forward is -z
		Take( native, 100, Osc.Bundle(
			Osc.Message( "/sl/eyeTrackedGazePoint", 0.5f, 0.25f, -1f ),
			Osc.Message( "/sl/xrfb/facew/EyesClosedL", 1f ),
			Osc.Message( "/sl/xrfb/facew/JawDrop", 0.6f ),
			Osc.Message( "/sl/xrfb/facew/LipCornerPullerL", 0.4f ) ) );
		native.Update( 105, values );

		var read = Read( values );
		Assert.Equal( 1f, read["EyeTrackingActive"] );
		Assert.Equal( 1f, read["ExpressionTrackingActive"] );
		Assert.Equal( 0.5f, read["v2/EyeX"], 3 );
		Assert.Equal( 0.25f, read["v2/EyeY"], 3 );
		Assert.Equal( 0f, read["v2/EyeOpenLeft"], 3 );
		Assert.Equal( 1f, read["v2/EyeOpenRight"], 3 );
		Assert.Equal( 0.6f, read["v2/JawOpen"], 3 );
		Assert.Equal( 0.4f, read["v2/MouthCornerPullLeft"], 3 );
		Assert.Equal( 0.4f, read["v2/MouthSmileLeft"], 3 );
		Assert.Equal( NativeSources.Kind.SteamLink, native.Eyes );
	}

	[Fact]
	public void ReadsVrchatEyeAngles()
	{
		var native = new NativeSources();
		var values = new FaceValues();

		// VRChat's pitch is positive down: -15 looks up
		Take( native, 0, Osc.Message( "/tracking/eye/CenterPitchYaw", -15f, 20f ) );
		Take( native, 0, Osc.Message( "/tracking/eye/EyesClosedAmount", 0.25f ) );
		native.Update( 1, values );

		var read = Read( values );
		Assert.Equal( MathF.Tan( 20f * MathF.PI / 180f ), read["v2/EyeX"], 3 );
		Assert.Equal( MathF.Tan( 15f * MathF.PI / 180f ), read["v2/EyeY"], 3 );
		Assert.Equal( 0.75f, read["v2/EyeOpen"], 3 );
		Assert.Equal( 0f, read["ExpressionTrackingActive"] );
		Assert.False( read.ContainsKey( "v2/JawOpen" ) );
	}

	[Fact]
	public void ReadsVrchatEyeVectors()
	{
		var native = new NativeSources();
		var values = new FaceValues();

		Take( native, 0, Osc.Message( "/tracking/eye/LeftRightVec", -0.2f, 0f, 1f, 0.2f, 0.1f, 1f ) );
		native.Update( 1, values );

		var read = Read( values );
		Assert.Equal( -0.2f, read["v2/EyeLeftX"], 3 );
		Assert.Equal( 0.2f, read["v2/EyeRightX"], 3 );
		Assert.Equal( 0.1f, read["v2/EyeRightY"], 3 );
		Assert.Equal( 0f, read["v2/EyeX"], 3 );
	}

	[Fact]
	public void ReadsTheVrchatFaceBlob()
	{
		var blob = new byte[102];
		blob[0] = 255; // right eye looking right
		blob[4] = 255; // left eye looking left
		blob[9] = 255; // left eye shut
		blob[14 + (int)Shape.JawOpen] = 51;
		blob[14 + (int)Shape.TongueOut] = 255;

		var native = new NativeSources();
		var values = new FaceValues();
		Take( native, 0, Osc.Message( "/tracking/face/v1", blob ) );
		native.Update( 1, values );

		var read = Read( values );
		Assert.Equal( 1f, read["v2/EyeRightX"], 3 );
		Assert.Equal( -1f, read["v2/EyeLeftX"], 3 );
		Assert.Equal( 0f, read["v2/EyeOpenLeft"], 3 );
		Assert.Equal( 1f, read["v2/EyeOpenRight"], 3 );
		Assert.Equal( 0.2f, read["v2/JawOpen"], 3 );
		Assert.Equal( 1f, read["v2/TongueOut"], 3 );
		Assert.Equal( NativeSources.Kind.VrchatFace, native.Face );
	}

	[Fact]
	public void LeavesOtherMessages()
	{
		var native = new NativeSources();
		Assert.False( native.Take( new OscMessage( "/avatar/parameters/v2/JawOpen", [1f], null, null ), 0 ) );
		Assert.False( native.Take( new OscMessage( "/chatbox/input", [], null, null ), 0 ) );
	}

	[Fact]
	public void StopsAndRestsWhenTheSourceGoesQuiet()
	{
		var native = new NativeSources();
		var values = new FaceValues();
		Take( native, 0, Osc.Message( "/sl/xrfb/facew/JawDrop", 0.6f ) );
		Take( native, 0, Osc.Message( "/sl/eyeTrackedGazePoint", 0f, 0f, -1f ) );
		native.Update( 1, values );

		native.Update( 2000, values );
		var read = Read( values );
		Assert.Equal( 0f, read["EyeTrackingActive"] );
		Assert.Equal( 0f, read["ExpressionTrackingActive"] );
		Assert.Equal( 0f, read["v2/JawOpen"] );
		Assert.Equal( NativeSources.Kind.None, native.Face );
	}

	[Fact]
	public void LetsVrcftWin()
	{
		var native = new NativeSources();
		var values = new FaceValues();
		Take( native, 0, Osc.Message( "/tracking/eye/CenterPitchYaw", 0f, 30f ) );
		native.Update( 1, values );

		// VRCFaceTracking starts: it sends the switch, and VRChat's eye messages besides, which are left alone
		values.SetParameter( "EyeTrackingActive", 1f, true );
		native.Silence = 2000;
		Take( native, 10, Osc.Message( "/tracking/eye/CenterPitchYaw", 0f, -30f ) );
		native.Update( 11, values );

		var read = Read( values );
		Assert.Equal( 1f, read["EyeTrackingActive"] );
		Assert.True( read["v2/EyeX"] > 0.5f );
		Assert.Equal( NativeSources.Kind.None, native.Eyes );

		// It stops: the other sources count again
		Take( native, 2500, Osc.Message( "/tracking/eye/CenterPitchYaw", 0f, -30f ) );
		native.Update( 2501, values );
		Assert.True( Read( values )["v2/EyeX"] < -0.5f );
	}
}
