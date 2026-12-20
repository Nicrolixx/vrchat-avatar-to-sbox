namespace VRChatToSbox.Baking
{
	/// <summary>
	/// What Unity calls: an avatar's bundle in, the file the "VRChat Avatars" addon wears in the normal Sandbox out.
	/// Everything goes through plain types, as Unity finds this by name.
	/// </summary>
	public static class SandboxBaker
	{
		/// <param name="bundle">The bytes of a .vrcbundle.</param>
		/// <param name="said">What the player should know: one line each.</param>
		public static byte[] Bake( byte[] bundle, out string[] said )
		{
			Log.Lines.Clear();
			try
			{
				var read = VrcAvatarBundle.Read( bundle );
				var info = Json.Deserialize<VrcAvatarInfo>( read.InfoJson );
				return VrcSandboxBaker.Bake( read, info, Model.Human(), null );
			}
			finally
			{
				said = Log.Lines.ToArray();
				Log.Lines.Clear();
			}
		}
	}
}
