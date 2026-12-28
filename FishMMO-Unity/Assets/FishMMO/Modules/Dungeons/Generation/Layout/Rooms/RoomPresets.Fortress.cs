using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Castles: wards behind gates, stairs up to a walk over the way one came, doors one has to go round for.</summary>
		static partial void AddFortress(List<string> texts)
		{
			texts.Add(@"room Gate Ward
role Start Normal
style Fortress
form Built Open
about The only way in goes under a murder gallery; from the ward behind it one can climb up and see how it was meant to be used.
level 1
::::::
 :::::
 :::::
......
\.!!./
level 0
......
v.....
v.....
  ..
  ..
mark guard 2,0,0
mark lookout 1,3,1
room Postern
role Start
style Fortress
form Built
about A back door with a bend in it, so that nobody can rush it.
level 0
 ...
 ...
..
.
mark guard 3,0
room Inner Ward
role Hub
style Fortress
form Built Open
weight 1.5
about A yard with a wall walk along two sides and a stair at each end of it. Whoever holds the walk holds the yard.
level 1
.......
 :::::.
 :::::.
::::::.
::::::.
::::  .
level 0
.......
^......
^......
.......
.......
....>>.
land StatuePlinth 3,3,0 s 1.5
mark lookout 3,0,1 6,3,1
mark foe 4,2,0 2,4,0
room Keep Hall
role Hub
style Fortress
form Built
about The great hall of the keep, open to the roof, with a gallery all round and two stairs that turn against each other.
level 1
......
. :::.
. :::.
.::: .
.::: .
......
level 0
......
.^....
.^....
....v.
....v.
......
mark lookout 5,2,1 0,3,1
mark foe 3,2,0
room Guard Hall
role Normal
style Fortress
form Built
about Two bays about a thick pier. The beds were in one, the fire in the other.
level 0
 ....
.....
.....
 ..
pier 2,2
stretch x 3 0-1
mark foe 1,1 4,1
room Killing Corridor
role Normal Passage
style Fortress
form Built
about Straight ahead is the door, and twice a breastwork stands across the way to it.
level 0
 .
...
...
...
...
...
low 0,2,n 1,2,n 1,4,n 2,4,n
stretch z 5 0-1
mark guard 1,1
mark foe 0,3
room Archers' Loft
role Normal
style Fortress
form Built
about A plank loft without a rail runs across the end of the room, just high enough to be out of reach.
level 1
.___.
 ::::
 ::::
:::::
level 0
.....
^....
^....
.....
stretch z 3 0-1
mark lookout 2,0,1
mark foe 2,2,0
room Broken Bastion
role Normal
style Fortress
form Built Open
about A corner tower's room with the corner shot away.
level 0
/...
.....
...##
\../
stretch x 1 0-1
mark foe 2,1
room Barrack Cells
role Normal
style Fortress
form Built
about Four sleeping cells on a crooked passage; two are still slept in.
level 0
.. ..
.....
. ...
.....
.. ..
mark foe 0,0 4,4
room Casemate
role Normal
style Fortress
form Built
about Three gun chambers side by side, open to one another only at the back.
level 0
/. . .\
.......
.. . ..
stretch z 1 0-1
mark foe 0,0 6,0
mark chest 3,0
room Turret Top
role Key Rest
style Fortress
form Built Open
about A round turret with a firing step in the middle, and the captain's chest on it.
level 0
oo.oo
o.2.o
..n..
o...o
oo.oo
level 1 air
mark key 2,1
mark guard 1,2
room Strongroom
role Key Treasure
style Fortress
form Built
about An outer room to be stopped in, a door's width, and the room that matters.
level 0
...
...
 .
..
..
mark key 1,1
mark chest 0,0
mark guard 1,3
room Captain's Yard
role MiniBoss
style Fortress
form Built Open
about A small yard about the stump of an old tower. The mounting block in the corner is the only height there is.
level 0
/...e2
......
.. ...
......
\.../
level 1 air
pier 5,3 5,2
mark boss 3,2
mark lookout 5,0
room Drawbridge Pit
role MiniBoss
style Fortress
form Built
about The bridge crosses over the champion's pit. One can go by above, but the key is not up there.
level 1
 ::  ..
 :::::.
.......
 :::::
 :::::
level 0
 ..>>
 .....
 .....
 .....
 \.../
pier 2,3 3,2 5,3 3,4
mark boss 3,2,0
mark lookout 3,2,1
room Throne Ward
role Boss
style Fortress
form Built
about The lord's own ward: the high seat on the left, the gate behind one, and the last door between two towers ahead.
level 0
  .EEE.
/.......\
.........
22w......
22w......
.........
.........
\..DDD../
level 1 air
pier 4,3 7,3 4,6 7,6
land Throne 0,3 e 1.6
mark boss 5,4
room The Breach
role Boss
style Fortress
form Built Open
about Half the yard's corner is gone. A broad stair leads up to the wall walk, which has lost its parapet, and out over the wall.
level 2 air
level 1
/..EE..\
________
  ::::::
  ::::::
::::::::
::::::::
::::::::
:::::::
level 0


^^......
^^......
........
........
.......#
...DD##
pier 4,4 6,4 3,6 6,6
mark boss 5,5,0
mark lookout 5,0,1
room Turning Stair
role Passage
style Fortress
form Built
about Two flights that turn back over each other. One hears feet above before one sees them.
level 2

.
.
level 1
:  .
 <<.
level 0
.>>
mark guard 3,1,1
room Bent Gate
role Passage
style Fortress
form Built
about In, sharply round a stump of wall, and out again; nobody has ever come through it running.
level 0
...
. .
...
.
low 2,0,s
mark guard 2,2
room The Last Guardroom
role Boss
style Fortress
form Built Open
about A square room with an archers' step along the corner behind the door.
level 0
/.....\
.......
D......
D......
....sss
.DD.222
level 1 air
pier 2,2 4,3 2,4
mark boss 2,2
mark lookout 5,5
");
		}
	}
}
