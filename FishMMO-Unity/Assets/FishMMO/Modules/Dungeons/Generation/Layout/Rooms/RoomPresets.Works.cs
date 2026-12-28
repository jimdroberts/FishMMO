using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Places of labour: gantries, pits, halls of machines, loading floors.</summary>
		static partial void AddWorks(List<string> texts)
		{
			texts.Add(@"room Loading Dock
role Start Normal
style Works
form Built Cave Open
about A dock as high as a cart, a track before it, and a side bay where the empty carts wait.
level 1 air
level 0
 22222
.n...n.
.......
.......
....
\../
land MineCart 3,2 e 1
mark foe 5,3
mark lookout 3,0
stretch x 4 0-2
");
			texts.Add(@"room Pithead
role Start
style Works
form Built Cave
about The way in is the top of a mine: a floor round an open shaft, and the first gallery running off at the bottom.
level 1
....
....
.::_
.::.
.::....
...
level 0


 ^.
 ^.
 ......
land MineCart 6,4,0 w 1
mark foe 3,4
");
			texts.Add(@"room Machine Hall
role Hub
style Works
form Built Cave
weight 1.5
about Two machines as high as the hall, gantries over and round them, and a way between that was never meant for people.
level 1
..........
::::.:::::
::  .  :::
::  .  :::
::::.:::::
::::......
 :::::::::
level 0
..........
.^........
.^  .  ...
..  .  ...
..........
..>>......
 ......../
mark foe 8,3 2,6
mark guard 4,3,1
mark lookout 8,0,1
stretch x 8 0-1
");
			texts.Add(@"room Quarry Road
role Hub Normal
style Works
form Cave Open
about The haul road climbs round the pit, a little at every corner, from the floor to the yard above.
level 1
::::::::
::::::::
::::::::
::::::::
::::::::
:::::::.
 ::::...
.._.....
level 0
.e111e22
.......2
.......s
.......3
.......s
.......
 ....
land OreBin 3,3 s 2
mark foe 2,2 5,4
mark guard 7,0
mark lookout 3,7,1
stretch x 3 0-1
");
			texts.Add(@"room Gantry Cross
role Normal
style Works
form Built Cave
about Two gantries along the walls and one between them, over a floor full of what they carried.
level 1
.::::::.
.::::::.
........
.::::::.
.::::::_
  ::::
level 0
 ......
 ..##..
 ......
 ......
 <<....
  ....
mark foe 3,0 5,3
mark lookout 4,2,1
stretch x 4 0-2
");
			texts.Add(@"room Crusher Pit
role Normal
style Works
form Built Cave
about A machine stands in a pit in the floor. One walks round it above, or under its jaws below.
level 1
..........
..::::::..
.._:  ::..
..::::::..
  ::::::
level 0

  ......
  ..  ..
  <<....
  ...../
mark foe 6,1 4,4
mark lookout 8,2,1
");
			texts.Add(@"room Ore Chute
role Normal
style Works
form Built Cave
about The loading floor has a chute through it. The ore went down that way, and so can anybody.
level 1
:..._::
:.!.:::
....:::
.::::::
:::::::
level 0
/......
.......
.......
.<<....
\...../
mark foe 5,1 3,4
mark lookout 3,2,1
");
			texts.Add(@"room Belt Hall
role Normal
style Works
form Built Cave
about A long belt runs down the hall at knee height. To be on it is to be seen, to be off it is to be slow.
level 1 air
level 0
..........
.e111111w.
..........
  ....
stretch x 5 0-2
mark foe 2,0 7,2
mark guard 4,1
");
			texts.Add(@"room Furnace Floor
role Normal Rest
style Works
form Built Cave
about Eight walls round one great furnace, and a gallery over half of it where it is too hot to stay.
level 1
/.....\
.:::::.
.:::::.
:::::::
:::::::
:::::::
:::::::
level 0
/.....\
.......
.......
^.....^
^.....^
.......
\...../
land Brazier 3,3 s 2
mark foe 1,2 5,2
mark lookout 3,0,1
");
			texts.Add(@"room Pay Office
role Key Treasure
style Works
form Built Cave
about The office hangs over the end of the hall, so that whoever sat in it could count heads. The strongbox is still there.
level 1
...:::
.._:::
::::::
::::::
::::::
level 0
   ...
   ...
^.....
^.....
...../
land Strongbox 0,0,1 s 1.4
mark key 1,0,1
mark chest 2,0,1
mark guard 1,1,1
mark foe 4,2
");
			texts.Add(@"room Pump Island
role Key Secret Normal
style Works
form Built Cave
about The sump has filled to the grating. The pump stands dry on its block, and so does what was left on it.
level 1 air
level 0
 ....
.~~~~.
.~1w..
.~1~~.
  ..
land OreBin 2,3 e 1
mark key 2,2
mark guard 4,2
mark foe 2,0
");
			texts.Add(@"room Foreman's Floor
role MiniBoss
style Works
form Built Cave
about Three machines in a row and a stand between two of them. There is always one more side to go round.
level 1 air
level 0
..222...
. n . ..
........
  .....
pier 4,3 6,3
mark boss 4,3
mark lookout 3,0
");
			texts.Add(@"room Press Room
role MiniBoss
style Works
form Built Cave
about Three presses stand where they were bolted down, and a loading stand looks over them.
level 1 air
level 0
/....e22
.. . .22
........
\.. ....
pier 2,3 6,3
mark boss 4,2
mark lookout 7,0
");
			texts.Add(@"room The Winding House
role Boss
style Works
form Built Cave
about A gantry runs the whole length of the hall with a broad stair at either end, and the way out is up there, behind whoever runs the place.
level 1
/.::::::::
..::::::::
..::::::::
E.::::::::
E.::::::::
..::::::::
..::::::::
\.::::::::
level 0
  <<.....\
  <<......
  ........
  .......D
  .......D
  ........
  <<......
  <<...../
pier 4,3 6,3 4,5 6,5
mark boss 5,3
mark lookout 1,2,1
");
			texts.Add(@"room The Slag Floor
role Boss
style Works
form Built Cave Open
about The hall opens to both sides past the door. A channel of slag cuts it across, and two casting stands look down on whoever comes in.
level 1 air
level 0
/...EE...\
..........
..~~~~~~..
\......../
 2w....e2
 2w....e2
  \.DD./
pier 3,2 7,2 4,4 6,4
mark boss 4,3
mark lookout 1,4 8,5
");
			texts.Add(@"room Catwalk
role Passage Normal
style Works
form Built Cave
about A catwalk with one corner in it, and halfway along the only stair to the floor below.
level 1
....:::::
:::.:::::
:::......
level 0
........\
....<<...
\........
mark guard 3,1,1
mark foe 7,0
stretch x 6 0-2
");
			texts.Add(@"room Tram Incline
role Passage
style Works
form Built Cave
about The tram went straight up through two storeys. There is a siding half way.
level 2
    ::::..
    ::::..
    ::
level 1
::::..ee
::::..ee
    ..
level 0
..ee
..ee
land MineCart 5,2,1 n 1
mark guard 8,0,2
mark foe 4,1,1
");
			texts.Add(@"room The Foundry Floor
role Boss
style Works
form Built Cave Open
about A casting floor with the loading step along one side and the props of a crane still in the way.
level 0
222....
nnn....
.......
D.....D
D.....D
DDD....
level 1 air
pier 5,2 2,4 6,4
mark boss 2,3
mark lookout 1,0
");
		}
	}
}
