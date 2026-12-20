using System.Globalization;
using System.IO;

namespace Sandbox
{
	public sealed partial class Model
	{
		public BoneCollection Bones;

		static Model _human;

		/// <summary>The body of s&amp;box's human, its bones only: human.txt lists them as the engine gives them.</summary>
		public static Model Human()
		{
			if ( _human is not null ) return _human;

			using var reader = new StreamReader( typeof( Model ).Assembly.GetManifestResourceStream( "human.txt" ) );
			var bones = new List<BoneCollection.Bone>();
			var parents = new List<int>();
			while ( reader.ReadLine() is { } line )
			{
				if ( line.Length == 0 || line[0] == '#' ) continue;

				var words = line.Split( ' ' );
				float Number( int i ) => float.Parse( words[i], NumberStyles.Float, CultureInfo.InvariantCulture );
				parents.Add( int.Parse( words[1], CultureInfo.InvariantCulture ) );
				bones.Add( new BoneCollection.Bone
				{
					Name = words[0],
					Index = bones.Count,
					LocalTransform = new Transform( new Vector3( Number( 2 ), Number( 3 ), Number( 4 ) ), new Rotation( Number( 5 ), Number( 6 ), Number( 7 ), Number( 8 ) ) ),
				} );
			}

			for ( var i = 0; i < bones.Count; i++ ) bones[i].Parent = parents[i] < 0 ? null : bones[parents[i]];
			return _human = new Model { Bones = new BoneCollection { AllBones = bones } };
		}
	}
}
