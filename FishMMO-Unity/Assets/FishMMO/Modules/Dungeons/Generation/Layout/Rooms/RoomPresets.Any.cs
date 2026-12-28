using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Rooms for any style: plain and small ones, and one of each large kind for places no style has any for.</summary>
		static partial void AddAny(List<string> texts)
		{
			texts.Add(@"room Plain Porch
role Start
style Any
form Built Cave Open
about A short hall that opens out on the inside.
level 0
 ..
 ..
....
....
mark guard 0,2
room Crooked Entry
role Start
style Any
form Built Cave Open
about In, a step to the side, and in again.
level 0
...
...
 ...
 ...
mark guard 3,3
room Four Ways
role Hub
style Any
form Built Cave Open
about A crossing of two broad halls with a pillar at each corner of it, tall in the middle.
level 1


  :::
  :::
  :::
level 0
  ...
  ...
.......
.......
.......
  ...
  ...
pier 3,3 4,3 3,4 4,4
land StatuePlinth 3,3 s 1.8
mark foe 1,3 5,3
room Split Hall
role Hub Normal
style Any
form Built Cave Open
about Two floors in one hall: a terrace over one half, and two ways up to it.
level 1
.....
.....
 ::: 
 :::
:::::
:::::
level 0


^...^
^...^
.....
.....
mark lookout 2,1,1
mark foe 2,4,0
room Bent Hall
role Normal
style Any
form Built Cave Open
about A broad hall with a corner in it.
level 0
/...
....
..
..
stretch x 2 0-1
mark foe 1,1
room Two Pillars
role Normal
style Any
form Built Cave Open
about A cross hall with a pillar to each side of the way.
level 0
 ...
.....
.....
 ...
pier 2,1 3,3
mark foe 0,1 4,2
room Low Shelf
role Normal
style Any
form Built Cave Open
about One side of the room lies higher than the other.
level 0
.....
.e22.
..22
level 1 air
mark lookout 3,2
mark foe 0,2
room Small Shrine
role Key Rest
style Any
form Built Cave Open
about A bay with an altar in it, and room to sit down.
level 0
 .
...
...
land Altar 1,0 s 1.1
mark key 1,1
room Dead End
role Key Secret Treasure
style Any
form Built Cave Open
about A passage somebody gave up on, with a bay at the end of it.
level 0
..
..
 .
 .
mark key 0,0
mark chest 0,0
room Back Room
role Treasure Secret
style Any
form Built Cave Open
about A small bent room behind another.
level 0
...
.#
mark chest 2,0
room Resting Place
role Rest
style Any
form Built Cave Open
about A quiet room with three corners and a fire.
level 0
/..
...
..
land CampfireRing 1,1 s 1
room Champion's Round
role MiniBoss
style Any
form Built Cave Open
about A block in the middle to run round, and a raised corner.
level 0
/...\
2....
n. ..
.....
\.. .
level 1 air
mark boss 3,3
room Old Arena
role Boss
style Any
form Built Cave Open
about A wide floor between four pillars, a high step along two sides, one way in and one way out.
level 0
/..EEE..\
.........
2.......2
2.......2
n.......n
.........
\..DDD../
level 1 air
pier 3,2 6,2 3,5 6,5
mark boss 4,3
room Short Stair
role Passage
style Any
form Built Cave Open
about A flight of stairs between two landings.
level 1
:  .
   ..
level 0
.>>
.
room Side Steps
role Passage
style Any
form Built Cave Open
about A few steps up over a sill and down again, with a bay to look out of.
level 0
  1
.e1w.
level 1 air
room The Low Stage
role Boss
style Any
form Built Cave Open
about A plain hall with a stage at its end, for a boss with little ground to stand on.
level 0
/.222.\
..nnn..
.......
D.....D
D.....D
\.DDD./
level 1 air
pier 2,4 5,4
mark boss 4,3
mark lookout 3,0
room The Small Pit
role Boss
style Any
form Built Cave Open
about A round pit six across. Two stumps in it are all there is to stand behind.
level 0
oo22oo
o.nn.o
D....D
D....D
o....o
ooDDoo
level 1 air
pier 2,4 4,4
mark boss 3,3
mark lookout 2,0
room The Broken Corner
role Boss
style Any
form Built Cave Open
about A hall with one corner fallen in and its pillars left standing at odds with one another.
level 0
...222.
...nnn.
.......
D.....D
D......
DDD...
level 1 air
pier 1,1 3,4 6,4
mark boss 4,3
mark lookout 5,0
room The Plain Hoard
role Treasure
style Any
form Built Cave Open
about Three cells each way and a chest in the middle. One comes in at any side and leaves by another.
level 0
...
...
...
mark chest 1,1
room The Stepped Hoard
role Treasure
style Any
form Built Cave Open
about The chest stands on a step in the corner, out of the wet.
level 0
22..
n...
....
\../
level 1 air
mark chest 1,0
room The Pillared Hoard
role Treasure
style Any
form Built Cave Open
about Four cells each way round one pillar, with the chest behind it.
level 0
/..\
....
....
\../
pier 2,2
mark chest 1,1
");
		}
	}
}
