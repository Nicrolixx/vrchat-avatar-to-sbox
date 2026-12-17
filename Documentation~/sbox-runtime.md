# The s&box runtime

The exporter installs its C# files and a shader in the s&box project. This page explains what they do, how to use
them from your game, how a frame goes and what the rig relies on. The runtime was run in a VR fork of s&box's Sandbox
game mode, on s&box 26.12.08a, on a flat screen, with one avatar and one player; it has not been tried in a
headset or with a second player yet.

## The files

| File in the s&box project | What it is |
| --- | --- |
| `Code/Avatar/VrcAvatarDefinition.cs` | `VrcAvatarDefinition`, the `.vrcav` game resource, with `VrcPhysBoneDefinition` and `VrcPhysBoneColliderDefinition` |
| `Code/Avatar/VrcAvatarBody.cs` | `VrcAvatarBody`: what a rig wears, whichever way the avatar came (a skeleton, a description, one or more models), and `VrcAvatarInfo`, the description |
| `Code/Avatar/VrcAvatarRig.cs` | `VrcAvatarRig`: one worn avatar |
| `Code/Avatar/VrcPhysBoneChain.cs` | `VrcPhysBoneChain`: one PhysBone, simulated |
| `Code/Avatar/Body/VrcAvatarPose.cs` | `VrcAvatarPose`: where every bone is, with the animations, the constraints and the PhysBones |
| `Code/Avatar/Body/VrcConstraint.cs` | `VrcConstraint`: one constraint at work |
| `Code/Avatar/Body/VrcContacts.cs` | `VrcContacts`: what of a player touches, and the receivers that feel it |
| `Code/Avatar/Body/VrcFace.cs` | `VrcFace`: looking around, blinking, lip sync |
| `Code/Avatar/Body/VrcUnitySpace.cs`, `VrcBodyDefinitions.cs` | Unity's numbers in the game's axes, and the entries of the description for all of this |
| `Code/Avatar/VrcAvatarState.cs` | `VrcAvatarState`: what is switched on, the blend shapes, the material slots and the bones that animations hold; `VrcAvatarLook` shows it on the models |
| `Code/Avatar/VrcAvatarParameters.cs` | `VrcAvatarParameters`: the avatar's parameters by name and number, and its menu (`VrcMenuDefinition`, `VrcMenuControl`) |
| `Code/Avatar/Expressions/VrcExpressions.cs` | `VrcExpressions`: the avatar's menu and animations at work for one player; `VrcSavedParameters` keeps saved parameters in `avatars/parameters.json` of the data folder |
| `Code/Avatar/Expressions/VrcWearer.cs` | `IVrcWearer`, what the expressions need from your player, and `VrcHands`, the gestures in one number |
| `Code/Avatar/Expressions/VrcAnimator*.cs`, `VrcBlendTrees.cs` | The FX controller as the exporter describes it, and the player of its layers, states, transitions and blend trees |
| `Code/Avatar/Expressions/VrcExpressionInputs.cs`, `VrcParameterSync.cs` | The parameters VRChat sets by itself (gestures, speed, seated...), and the synced ones as one short text |
| `Code/Avatar/VrcAvatarBundle.cs` | `VrcAvatarBundle`: reads and checks an avatar [bundle](bundle-format.md) |
| `Code/Avatar/VrcAvatarBuilder.cs` | `VrcAvatarBuilder`: makes a bundle's textures, materials and models in memory |
| `Assets/shaders/avatar/vrc_toon.shader` | The toon surface shader every exported material uses |

They have no dependency on a particular game. In the package they are kept in `Sbox/`, each with a `.txt` suffix so
that Unity does not try to compile them; the suffix is dropped when they are installed.

## What your game must provide

- **A body on the engine's human skeleton**: a `SkinnedModelRenderer` whose model has the bones of
  `models/citizen_human/human.vmdl` (`pelvis`, `spine_0`, `arm_upper_L`, `hand_R`, `finger_index_0_L`, ...). The rig
  was only run on that model.
- **That body animated as usual.** Walking, crouching, IK, finger poses: whatever your game does to the body, the
  avatar follows, because it copies the body's pose bone by bone.
- **A call every frame**, after the engine has finished animating (see [How a frame goes](#how-a-frame-goes)).

## The API

```csharp
public sealed class VrcAvatarBody
{
    public string Key { get; }                        // tells two avatars apart: a compiled avatar's file path
    public VrcAvatarInfo Info { get; }                // bone map, visemes, PhysBones...
    public bool IsValid { get; }

    public static VrcAvatarBody From( VrcAvatarDefinition definition );   // a compiled avatar
    public void Release();                            // frees the textures of an avatar built in memory
}

public sealed class VrcAvatarRig
{
    public readonly VrcAvatarBody Avatar;             // the avatar
    public readonly VrcAvatarInfo Definition;         // its description
    public readonly SkinnedModelRenderer Body;        // the body it is worn on
    public readonly SceneModel[] SceneModels;         // the avatar's own scene objects, one per model
    public bool IsValid { get; }                      // false once the body or a scene object is gone

    public VrcAvatarRig( VrcAvatarBody avatar, SkinnedModelRenderer body );
    public readonly VrcAvatarPose Pose;               // where its bones are, its PhysBones and constraints
    public readonly VrcContacts Contacts;             // what of it touches and feels
    public readonly VrcAvatarState State;             // what is switched on; written by the animations or by your game
    public readonly VrcAvatarParameters Parameters;   // written by PhysBones, contacts and the voice
    public Vector3 EyePosition { get; }

    public void Update( in VrcAvatarFrame frame );
    public void Destroy();
}
```

| Member | Meaning |
| --- | --- |
| Constructor | Builds the bone map, the rest pose offsets, the scale, the PhysBone chains and the morph indices. It can throw when the avatar's model cannot be used: catch the exception and keep the default body |
| `VrcAvatarFrame.HideHead` | Collapse the head and everything under it to a point, but for what VRCHeadChop says. Pass true for the local player in first person or in VR, so they do not see the inside of their own head |
| `VrcAvatarFrame.Viewer` | Whether the body is currently hidden from its owner. s&box's `PlayerController` tags the body object `viewer` in first person; pass `body.GameObject.Tags.Has( "viewer" )` and the avatar is hidden the same way |
| `VrcAvatarFrame.PhysBones` | Simulate PhysBones this frame. Off leaves hair, tails and clothes stiff |
| `VrcAvatarFrame.Own`, `InVR`, `OnSeat` | It is the local player's avatar (it then sets the synced parameters too); that player is in VR; the player sits and is not in VR, so the hips stay on the seat |
| `VrcAvatarFrame.Look`, `Faces` | The way the player looks, and where the faces around are: the eyes follow and meet them |
| `VrcAvatarFrame.Around` | Everyone's `Contacts` as they were last frame: their hands push the PhysBones. Nothing for a game without it |
| `Destroy()` | Deletes the avatar's scene objects and shows the body again |
| `VrcAvatarBody.From( definition )` | Wraps a compiled avatar: one model, whose bones are the skeleton. Make it once per avatar and share it between the players who wear it |

**Changed since 0.1.0:** the rig's constructor took a `VrcAvatarDefinition`; it now takes a `VrcAvatarBody`, so that
the same rig wears a compiled avatar and one built in memory from a bundle. Replace `new VrcAvatarRig( definition,
body )` with `new VrcAvatarRig( VrcAvatarBody.From( definition ), body )`. `SceneModel` became `SceneModels`.
`Update` took three booleans; it now takes a `VrcAvatarFrame`.

### Toggles, gestures and faces

An avatar exported with its menu (the default for a game) carries its FX controller, its parameters and its menu; see
[Toggles, gestures and expressions](expressions.md). A compiled avatar has none. To play them, make one
`VrcExpressions` per rig and update it **before** the rig, every frame:

```csharp
var expressions = new VrcExpressions( avatar, rig.Parameters, rig.State );

// Each frame, before rig.Update
expressions.Update( wearer, distanceFromCamera );

// From your menu
expressions.Press( control ); expressions.Release( control ); expressions.Set( "Hat", 1f ); expressions.Reset();

// When the avatar is taken off: saves what is to be kept
expressions.Stop();
```

`VrcExpressions.Local` is the one of the local player, for your menu; `avatar.Info.Menus` is the menu to show. Far
avatars are played less often: pass how far the body is from the camera.

`wearer` is your player, as an `IVrcWearer`:

| Member | What to give |
| --- | --- |
| `IsProxy` | The player belongs to another machine |
| `Body` | The body's world transform: the speed and turn parameters come from it |
| `Upright` | 1 standing, less when crouched; null when your game does not know |
| `ReadHands()` | The local player's gestures (0 neutral, 1 fist, 2 open, 3 point, 4 victory, 5 rock, 6 gun, 7 thumb up), their weights, and whether they are grounded, seated, away, muted, in VR. Only asked for the local player |
| `SharedHands`, `ShareHands( hands )` | A `[Sync]` value of your player, set by the owner: `hands.Pack()` is one `int`, `VrcHands.Unpack` reads it back |
| `SharedParameters`, `ShareParameters( text )` | A `[Sync]` string of your player, set by the owner. It changes up to ten times a second while a slider moves; each peer checks it against the avatar it shows |

How the player makes gestures is your game's: the fingers of VR controllers, keys, a menu.

### Contacts between players

Once all the rigs are updated, call `rig.Contacts.Place()` for each of them, put the contacts of everybody in one list,
then call `rig.Contacts.Feel( list, own, Time.Delta )` for each. A player in the default body takes part with
`new VrcContacts( body.Model )`, placed with `Place( body.SceneModel, scale )`. Pass the same list to the next frame's
`Update` as `Around`.

### Grabbing PhysBones

The chains do the moving; which hand takes what is your game's part. `chain.Nearest( hand, radius, out distance )`
finds the bone near a hand, `chain.Grab( joint, target )` takes it, set `chain.GrabTarget` every frame while it is held,
and `chain.Release( pose )` lets go, leaving it posed or not. Look at `chain.Definition.GrabSelf`, `GrabOthers`,
`PoseSelf` and `PoseOthers` first. It is enough to send the start and the end of a hold to the other players: each
game can follow that player's hand by itself. Check what another player sends as you would any message.

`Update` hides the body (and the clothes bone-merged onto it) by turning off their rendering; the body is still
animated and still carries what the player holds.

## A complete system

One rig per player, the choice synced to everyone, and the rigs updated at the right moment. This is the system
that game uses, shortened and with the game-specific parts taken out. The version below compiles on s&box 26.12.08a
but was not run as written, so treat it as a model to adapt.

```csharp
/// On the player's object: the avatar this player wears, known to every client.
public sealed class AvatarWearer : Component
{
    [Property] public SkinnedModelRenderer Body { get; set; }

    /// The path of the .vrcav file, empty for the default body. Set by the owner.
    [Sync] public string AvatarPath { get; set; }

    /// True for the player who should not see their own head (first person, VR).
    public bool HideOwnHead { get; set; }
}

public sealed class AvatarSystem : GameObjectSystem<AvatarSystem>
{
    readonly Dictionary<AvatarWearer, VrcAvatarRig> _rigs = new();
    readonly HashSet<string> _missing = new();

    public AvatarSystem( Scene scene ) : base( scene )
    {
        // The engine animates at Stage.UpdateBones and again at Stage.FinishUpdate, order 0. Go after both.
        Listen( Stage.FinishUpdate, 50, UpdateAvatars, "Avatars" );
    }

    void UpdateAvatars()
    {
        if ( Scene.IsEditor ) return;

        foreach ( var (wearer, rig) in _rigs.ToArray() )
        {
            if ( wearer.IsValid() && rig.IsValid ) continue;
            rig.Destroy();
            _rigs.Remove( wearer );
        }

        foreach ( var wearer in Scene.GetAllComponents<AvatarWearer>() )
        {
            var path = wearer.AvatarPath ?? "";
            _rigs.TryGetValue( wearer, out var rig );

            // The player changed avatar, or the game gave them another body
            if ( rig is not null && (rig.Avatar.Key != path || rig.Body != wearer.Body) )
            {
                rig.Destroy();
                _rigs.Remove( wearer );
                rig = null;
            }

            if ( rig is null && path.Length > 0 && wearer.Body.IsValid() && !_missing.Contains( path ) )
            {
                // An avatar this client does not have: keep the default body, and ask only once
                if ( !ResourceLibrary.TryGet<VrcAvatarDefinition>( path, out var definition ) || !definition.Model.IsValid() || definition.Model.IsError )
                {
                    _missing.Add( path );
                    continue;
                }

                try { rig = _rigs[wearer] = new VrcAvatarRig( VrcAvatarBody.From( definition ), wearer.Body ); }
                catch ( Exception e ) { Log.Warning( e, $"Avatar '{path}' could not be worn" ); _missing.Add( path ); }
            }

            rig?.Update( new VrcAvatarFrame
            {
                HideHead = !wearer.IsProxy && wearer.HideOwnHead,
                Viewer = wearer.Body.GameObject.Tags.Has( "viewer" ),
                PhysBones = true,
                Own = !wearer.IsProxy,
                Look = wearer.Body.WorldRotation.Forward,
            } );
        }
    }
}
```

Things the real system also does, which you will want:

- **Let the player choose.** The original keeps the choice in a saved console variable and exposes a console command that
  lists `ResourceLibrary.GetAll<VrcAvatarDefinition>()` and accepts a file path, a folder name or the avatar's
  display name. The owner copies the choice into the synced property.
- **Guard `Update` with a try/catch** per player, so that one broken avatar does not stop the others.
- **A switch for PhysBones**, for slow machines and crowded servers.

Remember that a compiled avatar another player wears can only be shown if this client has its files: such avatars
have to be part of the published game. The other way is a [bundle](bundle-format.md): one file the game downloads
from wherever you host it and builds in memory with `VrcAvatarBundle.Read` and `VrcAvatarBuilder.BuildAsync`
(see the example at the end of that page, and [Avatar servers](avatar-server.md)).

## How a frame goes

1. Your game animates and poses the player's body as it always does.
2. At `Stage.FinishUpdate`, each humanoid bone of the avatar takes the world rotation of the body's bone of the same
   role, through an offset computed once from both rest poses. Limb bones are matched by the direction they point
   in, so an avatar made in a T pose lies correctly on a body made in an A pose.
3. The hips are moved so that the avatar's view point sits on the body's eyes. With `OnSeat`, they stay on the body's.
4. Each arm is bent with a two-bone IK so that the hand lands exactly on the body's hand: held tools stay in the
   avatar's hands. An arm that is too short gets up to a fifth longer for that; beyond, the hand stops short.
5. Each leg is bent so that the sole is where the body's sole is, whatever the length of the avatar's legs and the
   height of its ankles. A step too long for the leg is made shorter, at the same height.
6. The face is worked out: the eyes look where the player looks, meet the faces near them and dart about, they blink, and
   the mouth follows `Voice.Visemes`. This goes on top of the animations (`VrcAvatarState.FaceMorphs`); with
   `State.EyesAnimated` or `State.MouthAnimated` it leaves that part to them.
7. Every bone is worked out once, after its parent and after the sources of its constraints: what an animation holds
   (`State.Bones`), then the body's pose, then the constraints, then the PhysBones that start there. Constraints,
   PhysBones and contacts work only while their own switch in `State` and the object they are on are on, and a PhysBone
   none of whose meshes shows is not simulated. PhysBones stop at 1,500 units from the camera. They move in steps of a
   sixtieth of a second and what is between two steps is shown, so they swing alike at any frame rate.
8. With `HideHead`, the head and everything under it is scaled to a point.
9. Every bone is written with `SceneModel.SetBoneWorldTransform`, and the bounds are set from the bones.

The bone map, from Unity's humanoid names to the engine's skeleton:

| Unity | Engine |
| --- | --- |
| Hips, Spine | `pelvis`, `spine_0` |
| Chest, UpperChest | `spine_1`, `spine_2` (an avatar without an UpperChest puts its Chest on `spine_2`) |
| Neck, Head | `neck_0`, `head` |
| Shoulder, UpperArm, LowerArm, Hand | `clavicle`, `arm_upper`, `arm_lower`, `hand` |
| UpperLeg, LowerLeg, Foot, Toes | `leg_upper`, `leg_lower`, `ankle`, `ball` |
| Thumb, Index, Middle, Ring, Little (Proximal, Intermediate, Distal) | `finger_thumb`, `finger_index`, `finger_middle`, `finger_ring`, `finger_pinky`, with `_0`, `_1`, `_2` |

Sides are `Left` and `Right` in Unity, `_L` and `_R` in the engine.

## What the rig relies on

- **The avatar is a standalone `SceneModel`, not a `SkinnedModelRenderer` component.** The engine animates a
  renderer component every frame (to its rest pose, for a model without an animation graph), so a pose written into
  one only holds if it is written last. Nothing else writes a scene model of your own, and it is how the engine
  itself poses its first person copies of a body.
- **`Model.Bones.AllBones[i].LocalTransform` is the bone's rest transform in model space**, not in its parent's
  space, on s&box 26.12.08a. The rig derives the parent-space transforms itself.
- **Bones come parents first** in the model, which the single-pass pose and the PhysBone builder count on. The
  exporter writes them that way.
- **The avatar is scaled so that its view point is at the body's eye height.** The player keeps their own height;
  a small avatar is enlarged and a tall one reduced.
- **Lip sync is driven by the rig.** The `.vmdl` also declares the engine's `viseme_*` morph frames, but on
  26.12.08a `Model.Morphs.GetVisemeMorph` returns 0 for them.
- **A mesh on the engine's error material is not skinned.** If part of the avatar stays in its rest pose while the
  rest follows the body, look at its material first, see [Troubleshooting](troubleshooting.md).

## Performance

Measured in the s&box editor with the test avatar (1,090 bones, 248 PhysBones of which 83 show at once, 14
constraints): 0.37 to 0.46 ms per frame for one avatar with its expressions, about 0.25 ms with PhysBones off. The pose
itself is 0.19 ms and 0.07 ms, and allocates nothing.

On the GPU, the same avatar seen at 1.4 m in a 896×621 view costs about 0.9 ms on an RTX 4090, 3 ms close up. The
cost is per pixel, so measure it seen from outside (in first person the avatar is not drawn) and at the resolution you
target: a headset draws many more pixels.

## Not done yet

- A ragdoll made from the avatar, and the avatar in a first person shadow: both still use the default body.
- A pose given to a PhysBone is not sent to players who join later.
- Nothing was tried in a headset. Expressions were checked with a second player on the same machine; contacts and hands
  between two players only with two bodies in one game.
