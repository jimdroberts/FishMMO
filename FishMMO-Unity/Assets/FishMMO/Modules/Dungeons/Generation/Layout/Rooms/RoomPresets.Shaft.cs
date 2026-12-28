using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Rooms round a well: winding ways, ledges one over another, bridges across.</summary>
		static partial void AddShaft(List<string> texts)
		{
			texts.Add(@"room Well Head
role Start Rest
style Shaft
form Built Cave Open
about One comes in on the brim of a small well and sees the way on at the bottom of it.
level 1
 /...\
 .:::.
 .:::.
 .:::.
 \.../
level 0

  ...
  ...
  .>>
land Brazier 3,1,0 s 1.2
");
			texts.Add(@"room Bridge Tower
role Start Normal
style Shaft
form Built Cave Open
about A round tower with one bridge straight across it, and a stair that climbs to the middle of the bridge.
level 1
 :::::::
 :::::::
 :::::::
.........
 :::::::
 :::::::
 :::::::
level 0
 xoo.oox
 o.....o
 o.....o
 .......
 o..^..o
 o..^..o
 xoo.oox
land StatuePlinth 4,1 s 1.4
mark guard 4,3,1
");
			texts.Add(@"room Great Well
role Hub
style Shaft
form Built Cave Open
weight 1.5
about Two rings round a well three storeys deep. Every way in the place opens on it somewhere.
level 2
/..::..\
.::::::.
.::::::.
.::::::.
.::::::.
.::::::.
.::::::.
\....../
level 1
/..>>..\
.::::::.
.::::::.
.::::::.
.::::::.
.::::::.
.::::::.
\....../
level 0

 ......
 ......
 ......
 ......
 ......
 ....>>
land Obelisk 3,3 s 2
mark foe 5,2
mark lookout 0,4,2
");
			texts.Add(@"room Crossing Shaft
role Hub
style Shaft
form Built Cave Open
about Two bridges cross over an eight sided floor, and a stair turns up to each arm.
level 1
    .
 :::.:::
 :::.:::
 :::.:::
.........
 :::.:::
 :::.:::
 :::.:::
    .
level 0

 /.....\
 .......
 ....<<.
 .......
 .>>....
 .......
 \...../
land Statue 4,4 s 1.4
pier 3,3 6,6
mark foe 2,2 6,6
mark lookout 4,1,1
");
			texts.Add(@"room Corner Well
role Normal
style Shaft
form Built Cave Open
about A gallery bends round two sides of a room whose far corner is one great curve.
level 1
.:::::
.:::::
.:::::
.:::::
.:::::
...__.
level 0
...oox
.....o
.....o
.<<...
......
......
mark foe 3,2
mark lookout 0,4,1
");
			texts.Add(@"room Terraced Brow
role Normal
style Shaft
form Built Cave Open
about Three terraces, each looking over the one below, and a ledge along the top.
level 1
  .....
:::::::
:::::::
 :::::
:::::::
level 0

222n222
2222222
 n...n
.......
mark lookout 6,0,1
mark foe 2,2 3,4
stretch x 4 0-2
");
			texts.Add(@"room Bell Shaft
role Normal Key
style Shaft
form Built Cave
about A shaft as high as a bell tower. Ledges climb it by turns, and from the highest one can jump all the way down.
level 2
::::.\
:::::.
:::::.
:::::_
::::::
::::::
::::::
level 1
/.>>::
.:::::
.:::::
::::::
::::::
::::::
::::::
level 0
/....\
......
......
^.....
^.....
......
\..../
land Statue 3,3 s 2
mark key 5,2,2
mark guard 0,1,1
mark foe 4,4
");
			texts.Add(@"room Keyhole Shaft
role Normal
style Shaft
form Built Cave Open
about A low hall that ends at a broken lip over a round pit. Down is one jump, up is one stair.
level 1
   :::
...::::
.._::::
...::::
   :::
level 0
   ..\
   <<..
   ....
   ....
   ../
mark foe 5,2 4,3
mark lookout 1,1,1
stretch x 1 0-2
");
			texts.Add(@"room Three Landings
role Normal
style Shaft
form Built Cave Open
about Three small floors, each a storey higher and off to one side, joined by broad steps.
level 2
     ....
     ....
      :
      :
      :::
      :::
level 1


::::  n
::::  n
::::::...
::::::...
level 0


....
....
....ee
....ee
mark foe 1,3 7,4,1
mark lookout 7,0,2
");
			texts.Add(@"room Plinth Round
role Key Treasure Rest
style Shaft
form Built Cave Open
about A round room as high as two, with a stepped plinth in its middle for whatever is kept here.
level 1 air
level 0
xoo.oox
o..s..o
o.222.o
..222..
o.222.o
o..n..o
xoo.oox
land Altar 3,3 s 1.4
mark key 2,3
mark chest 4,3
mark guard 1,1 5,5
");
			texts.Add(@"room Hanging Loft
role Key Normal Secret
style Shaft
form Built Cave
about What one came for lies on a loft in the middle of the room, seen from everywhere, with the stair on its far side.
level 1
::::::
::::::
::._::
::._::
::::::
::::::
::::::
level 0
/....\
......
......
......
..^...
..^...
\..../
pier 2,2 4,2 4,4
mark key 2,2,1
mark guard 4,5
mark foe 1,2
");
			texts.Add(@"room Newel Round
role MiniBoss
style Shaft
form Built Cave Open
about A fight round one great newel post: who runs, and which way, is all of it.
level 1 air
level 0
/...\
.....
.. ..
.s2s.
 222
pier 1,1 4,1
mark boss 2,1
mark lookout 2,4
");
			texts.Add(@"room Judged Well
role Boss
style Shaft
form Built Cave Open
about One steps out on a balcony, sees the whole pit, and goes down a broad stair into it.
level 1
::::::::
::::::::
::::::::
::::::::
::::::::
::::::::
::::::::
::::::::
  _.._
  .DD.
level 0
oo.EE.oo
o......o
........
........
........
........
...vv...
\..vv../
pier 2,2 6,2 3,4 5,4
mark boss 3,2
land Obelisk 0,4 e 1.6
");
			texts.Add(@"room Crown Gallery
role Boss
style Shaft
form Built Cave Open
about A gallery bends round the far end of the arena, with a broad stair up either side and the way out in its middle.
level 1
/...E...\
.........
..:::::..
:::::::::
:::::::::
:::::::::
:::::::::
level 0
/.......\
.........
.........
^^.....^^
^^.....^^
.........
\..DDD../
pier 4,2 5,2 4,5 5,5
mark boss 4,3
mark lookout 2,0,1 6,0,1
");
			texts.Add(@"room Winding Stair
role Passage
style Shaft
form Built Cave
about A stair that winds three storeys up round a solid pillar.
level 2
.....
:   :
:   :
:   :
:::::
level 1
:
:   ^
:   ^
:   .
:::..
level 0
.
.
.
.
.>>
");
			texts.Add(@"room Plank Walk
role Passage Normal
style Shaft
form Built Cave Open
about A walk of three bends over a deep floor. Whoever goes down has one stair back up.
level 1
:::::...
:::::.::
::....::
::.:::::
...:::::
level 0
/.......
...>>...
........
........
......./
pier 2,2 5,3
mark foe 6,2 1,3
mark guard 4,2,1
stretch x 6 0-2
");
			texts.Add(@"room Twin Newels
role MiniBoss
style Shaft
form Built Cave Open
about Two solid stubs of an old stair, and between them a raised stand that is easy to hold and easy to be cut off on.
level 1 air
level 0
 .222.
.. n ..
.......
.......
 .....
pier 2,3 5,3 3,4 4,4
mark boss 3,3
mark foe 3,0
");
			texts.Add(@"room The Foot of the Well
role Boss
style Shaft
form Built Cave Open
about The round floor at the very bottom, with three stumps of the stair that once came down here.
level 0
oo22oo
o.nn.o
D....D
D....D
o....o
ooDDoo
level 1 air
pier 1,3 5,3 3,4
mark boss 3,3
mark lookout 3,0
");
		}
	}
}
