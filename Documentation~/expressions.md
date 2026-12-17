# Toggles, gestures and expressions

An avatar's FX controller, its expression parameters and its expressions menu are exported with it, as a description a
game plays by itself: no Unity animator, no clip file. This page says what is converted, what is not, and what the JSON
looks like, for who plays it in another game.

The controller is read on the **built** copy of the avatar, after VRCFury or NDMF ran, so what those tools add is there.

## What is converted

| In Unity | In the export |
| --- | --- |
| Layers | Weight, override or additive, the avatar mask (on transforms) |
| States | Motion, speed and its parameter, motion time, cycle offset and its parameter, Write Defaults |
| State machines and sub state machines | Unfolded: states are in one list, entries and exits are *nodes* |
| Transitions | From a state, from any state, from entries and exits. Conditions, exit time, duration in seconds or relative, offset, interruption source, ordered interruption, "can transition to self" |
| Blend trees | 1D, the three 2D kinds, Direct (also normalised), in each other, time scale |
| Clips | Float and object curves, loop. Curves that follow a parameter (animated animator parameters) too |
| VRChat state behaviours | Parameter driver (set, add, random, copy with its range, local only), layer weight control, and tracking control for the eyes and the mouth |
| Menu | All the pages, buttons, toggles, radials, two and four axis puppets, their labels, and their icons as 128 pixel textures |
| Expression parameters | Name, type, default, synced, saved |

What the animations can change:

| Binding | Notes |
| --- | --- |
| `GameObject.m_IsActive` | Objects hidden at first are exported when something can show them |
| `Renderer.m_Enabled` | The same |
| `blendShape.*` | A shape nothing can move is baked, not exported |
| `m_Materials.Array.data[i]` | Every material the slot can get is exported |
| `material.*` | Properties the [material conversion](conversion-reference.md) knows. The others are named in the report |
| Transform position, rotation, scale | In the bone's own space |
| PhysBones, contacts, constraints | On or off. For constraints also the weight, the sources' weights and "freeze to world" |

A mesh or a bone with a scale of 0 that something can make larger is exported at its full size, hidden by default.

## What is left out

- **Poses.** Humanoid muscle curves: the game animates the body. The report says how many there were. Only the FX
  controller is read, not the Base, Additive, Gesture and Action ones.
- **Adult content.** Penetration systems (SPS, TPS, DPS), their contacts, layers and menu entries, and what its name
  says is adult. There is no option to bring it in.
- **What you unticked** in the window's list of toggles. Those stay at their default, and what only they show is not
  exported. An unticked entry that is not in the built menu is a warning in the report: check that avatar.
- **What has no effect**: curves that never change anything, states nothing leads to, layers that write nothing,
  parameters nobody reads, and the menu entries that only drove those. An emote or a "stand still" entry goes this way.
- **VRCFury's parameter compressor.** Parameters it sends in turns over a few synced ones are sent as they are.
- Audio, particles, lights, and any component not in the table above.
- Camera, menu and animation *tracking control* other than the eyes and the mouth, playable layer control, temporary
  pose space, locomotion control.

## The description

Everything is in the avatar's JSON description (`avatar.json`, or the INFO section of a [bundle](bundle-format.md)), next
to what [file formats](file-formats.md) describes. A value that is the default shown below is not written. Curves are
sampled at 60 a second and reduced to the points a straight line between them cannot replace, within a difference
nobody sees (0.05 of 100 for a blend shape, 0.02 mm, 0.0003 for a rotation or a scale, or 0.2 % of what the curve covers).
A clip, a tree or a target used twice is written once.

### `Parameters`

```json
{ "Name": "Hat", "Type": "Bool", "Default": 0, "Synced": true, "Saved": true }
```

`Type` is `Float`, `Int`, `Bool` or `Trigger`. Every other place refers to a parameter by its place in this list. The
ones VRChat feeds (`GestureLeft`, `Viseme`, `Upright`...) are in it when something reads them: the game has to set them.

### `Menus`

`Menus[0]` is the first page.

```json
{ "Controls": [
  { "Name": "Clothes", "Type": "SubMenu", "Menu": 1, "Icon": 12 },
  { "Name": "Hat", "Type": "Toggle", "Parameter": "Hat", "Value": 1 },
  { "Name": "Hue", "Type": "RadialPuppet", "Axes": ["Hue"] } ] }
```

`Type` is `Button`, `Toggle`, `SubMenu`, `RadialPuppet`, `TwoAxisPuppet` or `FourAxisPuppet`. `Axes` has one, two or four
parameter names, `Labels` what is written at the end of each axis, `Icon` a texture of the description.

### `Animator`

```
Animator
  Holds      a state that was left out had Write Defaults off
  Targets    what is changed: Kind, Index, Sub, Default, Outputs
  Clips      Length (s), Loop, Fixed + Values, Curves: [ Target, Times, Values ]
  Trees      Type, X, Y, Normalized, Children: [ Motion, X, Y, Parameter, Speed ]
  Layers     Weight, First, Additive, Masked, Start, States, Any, Nodes
```

**Targets.** `Kind` says what `Index` and `Sub` are:

| Kind | What | `Index` | `Sub` | Numbers |
| --- | --- | --- | --- | --- |
| 0 | Object | object | | 1: 0 or 1 |
| 1 | Mesh | mesh | | 1: 0 or 1 |
| 2 | Morph | morph | | 1: 0 to 1 |
| 3 | Material property | mesh | | 1, see `Outputs` |
| 4 | Material slot | mesh | slot | 1: a material |
| 5, 6, 7 | Bone position, rotation, scale | bone | | 3, 4 (x y z w), 3 |
| 8 | PhysBone | PhysBone | | 1: 0 or 1 |
| 9 | Contact | contact | | 1: 0 or 1 |
| 10 | Constraint on | constraint | 1 for its second switch | 1 |
| 11 | Constraint weight | constraint | | 1 |
| 12 | Constraint frozen to the world | constraint | | 1 |
| 13 | Constraint source weight | constraint | source | 1 |
| 14 | Parameter | parameter | | 1 |

`Default` is the value before any animation, what Write Defaults writes. `Outputs` says what a material property is in
the converted materials: for each, `Material`, the shader parameter `Key`, the `Component` of a vector (−1: all of it),
and `Scale` and `Offset` from Unity's number.

**Motions.** A number below the count of clips is a clip, past it a tree, −1 is nothing. In a clip, `Fixed` lists the
targets that stay at one value and `Values` those values one after the other. A curve has its `Times` in seconds and a
value (1, 3 or 4 numbers) for each. A material slot or a switch steps, the rest goes straight from point to point. A tree
only contains trees that come before it.

**Places.** In a layer, a place is a state (`0` to the count of states − 1) or, past it, a node: `Nodes[place − states]`.
A node is an entry or an exit: the first of its `Choices` whose conditions hold is taken, else its `Default`. At the very
start Unity goes from default to default and does not look at the choices.

**Transitions**, in `States[].Transitions`, `Any` and `Nodes[].Choices`:

```json
{ "To": 3, "If": [5, 1, 0, 7, 3, 0.5], "HasExit": true, "Exit": 0.9, "Duration": 0.1, "Relative": true,
  "Interruption": 1, "Ordered": true, "NotToSelf": true }
```

`If` has three numbers for each condition: the parameter, how it is compared (1 is true, 2 is false, 3 greater, 4 less,
6 equal, 7 not equal) and to what. All have to hold. `Interruption` is 0 none, 1 source, 2 destination, 3 source then
destination, 4 destination then source.

**States** can also have `Holds` (Write Defaults off), `Speed`, `SpeedParameter`, `TimeParameter`, `Offset`,
`OffsetParameter`, `Eyes` and `Mouth` (1: the game moves them from now on, 2: the animations do), `Layers` (weight of
another layer, and in how many seconds) and `Drivers`: `Kind` 0 set, 1 add, 2 random, 3 copy, with `To`, `From`,
`Value`, `Min`, `Max`, `Chance`, `NoRepeat`, `Range` and `Local`.

## Playing it like Unity

These were measured in Unity 2022.3, with small controllers played frame by frame. They are what is easy to get wrong.

- The first layer is always at full weight.
- A layer lies over the result of the ones below. A state that says nothing about a target leaves it alone.
- With Write Defaults on in every state, a target no layer writes goes to its default. With one state that has it off,
  the target keeps its last value.
- In a blend tree the part of the weights that do not have a target counts as its default (Write Defaults on) or as what
  is below (off). Null children do not count.
- A material or a switch follows the heavier side, and changes at more than half of a transition.
- At most one transition starts in an update. An exit time below 1 is met once per round, one of 1 or more once.
- A state's length is the weighted length of its clips, with the parameters as they are now. Below a total weight of 1 it
  is divided by that weight.
- A negative state speed plays the motion mirrored, time still goes forward.
- A transition that may be interrupted at all may be by *any state*. What was shown at that moment stays still and is
  blended from. The state it left stays the current one.
- Interrupted transitions follow **Ordered**: only transitions before the one that plays are looked at. With *source then
  destination* and Ordered, the destination's transitions are never looked at.
- A material property that an animation holds goes to every material of the mesh that has it, also when the value is the
  default. One that no animation holds leaves each material its own value.

### Known differences

Two effects of Unity are mistakes nobody wants, and a player does not have to copy them. A Direct tree with Write
Defaults off multiplies everything below it, whatever it writes. A transition between a state with Write Defaults on and
one with it off drops the whole avatar towards its defaults while it plays. Mixing them in a layer is warned against by
every avatar tool.

A clip with no effect is left out of a Direct tree, though it counted in the length of the state. Only the pace of a
moving Direct tree whose weights do not add up to 1 can differ.

## Checking a conversion

The report, in the window or in the log of a command line export, has lines about it: how many layers, states, clips, targets, parameters
and menu entries were written, and what was animated but not converted.
