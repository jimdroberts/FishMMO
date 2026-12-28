using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Sealed stores: round and eight-sided rooms on spokes, a ring round a core, necks to be shut.</summary>
		static partial void AddVault(List<string> texts)
		{
			texts.Add(@"room Lock
role Start Passage
style Vault
form Built Cave
about A room, a throat with room for one, and a room again. It was built to be shut at either end.
level 0
/.\
...
 .
...
\./
mark guard 1,3
room Sealed Landing
role Start
style Vault
form Built Cave
about An eight-sided hall under a low dome, with a door in every other side.
level 1

 ::
 ::
level 0
/..\
....
....
\../
mark guard 3,1
room Ring and Core
role Hub
style Vault
form Built Cave
weight 1.5
about A ring runs round a tall core, and two spokes lead in. From anywhere on the ring one is out of sight of half of it.
level 1


  :::
  :::
  :::
level 0
/.....\
.  .  .
. ... .
. ... .
. ... .
.  .  .
\...../
land Obelisk 3,3 s 1.6
mark foe 0,3 6,3
mark guard 3,1
room Spoked Rotunda
role Hub
style Vault
form Built Cave
about A wide round hall with a drum of machinery on steps in its middle and a short spoke at each quarter.
level 1

 :::::::
 :::::::
 :::::::
 :::::::
 :::::::
 :::::::
 :::::::
level 0
    .
 xoo.oox
 o..s..o
 o.222.o
...222...
 o.222.o
 o..n..o
 xoo.oox
    .
land ArcaneFocus 4,4 s 1.8
mark lookout 3,3
mark foe 2,4 6,4
room Half Drum
role Normal
style Vault
form Built Cave
about Half of a great drum, the flat side full of doors.
level 0
xoooox
o....o
o....o
......
pier 3,2
mark foe 2,1 4,1
room Curved Gallery
role Normal Passage
style Vault
form Built Cave
about It bends all the way, so one never sees more than the next few steps of it.
level 0
xoo...
o.....
o..
...
stretch x 5 0-1
mark foe 1,1
room Hourglass
role Normal
style Vault
form Built Cave
about Two halls that share a waist. What is in the second one hears the first.
level 0
/..\
....
 ..
/..\
....
\../
mark foe 1,1 2,4
room Valve Balcony
role Normal
style Vault
form Built
about A balcony without a rail over a deep square store, with one stair along the wall.
level 1
/..\
.__.
 :::
 :::
::::
::::
level 0


^...
^...
....
\../
mark lookout 2,0,1
mark foe 2,4,0
room Lens
role Normal
style Vault
form Built Cave
about A long hall with round ends and two pillars where the light should be.
level 0
oo...oo
o.....o
o.....o
oo...oo
pier 3,2 4,2
mark foe 1,1 5,2
room Drum Store
role Normal Treasure
style Vault
form Built Cave
about Two round bays run into one another, each with its lid gone.
level 0
/.\
....\
\....
  \./
mark foe 1,1
mark chest 3,3
room Strong Cell
role Key Treasure Secret
style Vault
form Built Cave
about A neck, and an eight-sided cell just wide enough for what is kept in it.
level 0
/.\
...
\./
 .
mark key 1,1
mark chest 1,1
room Core Sample
role Key Rest
style Vault
form Built Cave
about A round cell with the thing itself standing in the middle, behind a rim of water.
level 0
oo.oo
o~~~o
.~.~.
o~~~o
oo.oo
level 1

 :::
 :::
 :::
land ArcaneFocus 2,2 s 1.5
mark key 2,1
room Warden of the Ring
role MiniBoss
style Vault
form Built Cave
about A short ring round a sealed block, and one raised bay of it from which the warden throws.
level 0
/.e22\
......
..  ..
......
\..../
level 1 air
pier 5,2 4,4
mark boss 4,3
mark lookout 4,0
room The Broken Seal
role MiniBoss
style Vault
form Built Cave
about A lock chamber round the broken block of the old seal, and a doctor's platform over the way in.
level 0
  2
  n
/...\
.. ..
.....
.. ..
level 1 air
mark boss 2,4
mark chest 2,0
room The Core
role Boss
style Vault
form Built Cave
about Straight in through the last door into a round-cornered hall as high as it is wide. The thing between the four pillars turns round.
level 1
  EEE
  :::
  :::
:::::::
:::::::
:::::::
:::::::
:::::::
:::::::
:::::::
level 0

  nnn
  nnn
oo...oo
o.....o
.......
.......
.......
o.....o
ooDDDoo
pier 2,5 5,5 2,8 5,8
mark boss 3,6
room The Sealed Hall
role Boss
style Vault
form Built
about An eight-sided hall with a sluice step round two of its sides. The door is one no hand opens until it is over.
level 0
 /.EEE.\
/.......\
2.......2
2.......2
n.......n
.........
\......./
 \.DDD./
level 1 air
pier 3,3 6,3 3,6 6,6
mark boss 4,3
mark lookout 0,2 8,2
room Spoke
role Passage
style Vault
form Built Cave
about A straight spoke with one swelling, where two can pass.
level 0
 /\
....
 \/
room Core Ramp
role Passage
style Vault
form Built Cave
about A ramp round a core of solid stone; one is at the top before one has seen the bottom.
level 1
::.
: .
: .
level 0
2e
n
.
room The Inner Lock
role Boss
style Vault
form Built Cave
about The chamber between two doors of a vault. Whoever comes in passes between two plinths meant for the guard.
level 0
oo...oo
o.....o
D.....D
D.....D
s.....s
2.DDD.2
level 1 air
pier 2,2 5,2 3,4 4,4
mark boss 3,2
mark lookout 0,5 6,5
");
		}
	}
}
