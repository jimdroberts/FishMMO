using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Palaces and their ruins: colonnades, pools and terraces, with a corner fallen in here and there.</summary>
		static partial void AddCourt(List<string> texts)
		{
			texts.Add(@"room Arcade Porch
role Start
style Court
form Built Open
about A deep porch behind a row of columns.
level 0
.....
.....
 ...
pier 1,1 2,1 3,1 4,1
mark guard 2,2
room Fallen Arch
role Start
style Court
form Built Open
about The gate has come down in the gateway. One climbs in over it.
level 0
..#
....
 ...
 .
mark guard 3,2
room Cloister
role Hub
style Court
form Built Open
weight 1.5
about An arcade round a drowned garden. A waist-high wall keeps one out of the water except where it does not.
level 1

  ::::
  ::::
  ::::
  ::::
level 0
/......\
........
..~~~~..
..~~~~..
........
\....../
pier 2,2 6,2 2,4 6,4
low 2,2,n 3,2,n 5,2,n 2,3,s 4,3,s 5,3,s
land StatuePlinth 4,2 s 1.8
mark foe 1,2 6,3
room Court of the Lost Corner
role Hub
style Court
form Built Open
about A terrace on one side, a court below it, and where the fourth corner was there is only rubble.
level 1
..:::::
..:::::
..  :::
..  :::
..:::::
._:::
._::
level 0
  .....
  .....
  <<...
  <<...
  .....
  ..#
  .#
land Statue 6,0,0 s 1.8
mark lookout 1,0,1 0,6,1
mark foe 5,3,0
room Exedra Hall
role Normal
style Court
form Built Open
about A long hall that swells in the middle into two bays with cut corners, made for talking and good for hiding.
level 0
  /.\
.......
.......
  \./
pier 2,2 5,2
stretch x 0 0-1
mark foe 3,0 3,3
room Fountain Room
role Normal Rest
style Court
form Built Open
about Eight-sided, with water all round a dead fountain.
level 0
/...\
.~~~.
.~.~.
.~~~.
\.../
level 1 air
land StatuePlinth 2,2 s 1.6
mark foe 2,0
room Broken Gallery
role Normal
style Court
form Built Open
about A gallery with its middle gone. One goes up at one end, jumps, and goes up again at the other.
level 1
.__:_.
 ::::
 ::::
::::::
level 0
...#..
^....^
^....^
......
mark lookout 1,0,1 4,0,1
mark foe 3,2,0
room Long Pool
role Normal
style Court
form Built Open
about Two walks along a still pool. Whoever steps in it is heard.
level 0
/....\
.~~~~.
\..../
stretch x 2 0-2
mark foe 5,1
room Garden Steps
role Normal
style Court
form Built Open
about The garden went up in steps, and what grew on the upper one is still looking down.
level 0
..e22
..e22
...
#..
level 1 air
mark lookout 4,0
mark foe 1,2
room Ruined Salon
role Normal
style Court
form Built Open
about No two walls of it are left that match.
level 0
...
..#..
 ....
 ..
stretch x 1 0-1
mark foe 3,1
room Pavilion
role Key Treasure
style Court
form Built Open
about A round pavilion on four columns, with something on the ground between them.
level 0
oo.oo
o...o
.....
o...o
oo.oo
pier 2,2 3,2 2,3 3,3
mark key 2,2
mark chest 2,2
mark guard 2,0
room Broken Study
role Key Secret
style Court
form Built Open
about A little room somebody left in a hurry, by the wall.
level 0
..
..
.#.
mark key 1,0
room Dancing Floor
role MiniBoss
style Court
form Built Open
about A round floor for dancing and a stand for the players at the end of it. The music has not stopped.
level 0
 222
  n
oo.oo
o...o
.....
o...o
oo.oo
level 1 air
pier 2,4 3,4 2,5 3,5
mark boss 2,4
mark lookout 1,0
room Orangery
role MiniBoss
style Court
form Built Open
about Two great planters to run round, and a raised corner where the oranges stood.
level 0
/....22
.. ..n2
.......
\. .. .
level 1 air
mark boss 2,2
mark lookout 6,0
room The Open Court
role Boss
style Court
form Built Open
about Colonnades with a high step along both sides, the sky above, and one corner of it all fallen in.
level 0
/..EEE..\
2.......2
2.......2
n.......n
.........
......#..
\..DDD.
level 1 air
pier 3,2 6,2 3,5 6,5
mark boss 4,3
mark lookout 8,1
room The Drowned Throne
role Boss
style Court
form Built Open
about The water came up through the floor and the queen did not move. One wades in below her terrace; the way on is behind her seat.
level 1
   EEE
   :::
:::::::::
:::::::::
:::::::::
:::::::::
:::::::::
:::::::::
level 0

   nnn
222222222
...nnn...
~~~~~~~~~
~~~~~~~~~
~~~~~~~~~
\..DDD../
pier 2,4 7,4 3,6 6,6
mark boss 4,4
mark lookout 1,2
room Fallen Arcade
role Passage
style Court
form Built Open
about A covered way that has come down slantwise; one goes from bay to bay round what fell.
level 0
..
...
 .#.
  ...
   ..
room Balustrade
role Passage Normal
style Court
form Built Open
about A walk above a hidden garden. The railing is gone, and a stair at the end leads down.
level 1
____.
::::
::::
:::::
level 0

....^
....^
.....
stretch x 1 0-2
mark foe 1,2,0
mark lookout 0,0,1
room The Small Court
role Boss
style Court
form Built Open
about A dais, two columns and a floor under a hand of water: a throne room for a family that had come down in the world.
level 0
/.222.\
..nnn..
~~~~~~~
D~~~~~D
D~~~~~D
\.DDD./
level 1 air
pier 1,3 6,3 3,4 4,4
land Throne 3,0 s
mark boss 4,3
mark lookout 2,0
");
		}
	}
}
