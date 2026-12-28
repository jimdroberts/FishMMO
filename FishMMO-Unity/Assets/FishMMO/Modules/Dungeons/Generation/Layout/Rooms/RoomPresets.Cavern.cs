using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Chambers the rock has made: lobes, columns, sinkholes, ledges.</summary>
		static partial void AddCavern(List<string> texts)
		{
			texts.Add(@"room Sloping Mouth
role Start
style Cavern
form Cave Open
about The way in ends on a shelf of rock. A slope goes down to the cave, and the hasty can jump.
level 1
 /.\
 ...:::
 .._::::
 ..:::::
  \:::::
   ::::
level 0

    ..\
    ...\
   ww...
   ..../
   \../
mark foe 6,3
land CampfireRing 2,1,1 s 1
");
			texts.Add(@"room Swallow Hole
role Start Normal
style Cavern
form Cave Open
about The ground has fallen in. The rim still holds, and a tongue of rubble leads down into the cave it opened.
level 1
 /...\
/.._..\
..:::..
..:::..
\.:::./
 \.../
level 0


....#
....#
 ..ee
mark foe 1,2
mark lookout 6,3,1
");
			texts.Add(@"room Cathedral Cave
role Hub
style Cavern
form Cave Open
weight 1.5
about A cave as wide as a church, two columns of living rock in it, and shelves with ways of their own on either side.
level 1
  :::::
 ::::::.\
:::::::..\
.:::: ::...
.::: ::::::
.::::::::::
  :::::::
  :::::::
level 0
  /...\
 /......\
/........\
..... .....
 ww. ...^..
 .......^..
  .......
  \...../
mark foe 4,6
mark lookout 9,3,1
");
			texts.Add(@"room Sinkhole Garden
role Hub Rest
style Cavern
form Cave Open
about A bowl in the rock: a path round the rim, a green ledge half way down, and still water at the bottom.
level 1
 /.....\
/.:::::.\
.:::::::.
.:::::::.
.:::::::.
.:::::::.
.:::::::.
\.:::::./
 \...../
level 0

  22n22
 22.n.22
 2.~~~.2
 2w~~~e2
 2.~~~.2
 22.s.22
  22s22
land BrokenColumn 4,4 s 1.6
mark foe 2,3 6,5
mark lookout 0,4,1
");
			texts.Add(@"room Three Lobes
role Normal
style Cavern
form Cave Open
about Three hollows grown into one, round a column that hides each from the others.
level 1 air
level 0
  /..\
  ....
/.. ...\
........
\..ss...
   22222
    222
mark foe 3,1 1,3
mark lookout 5,6
");
			texts.Add(@"room The Throat
role Normal Passage
style Cavern
form Cave
about Two caves, one a storey over the other, and one steep squeeze between them.
level 1
::::  /..\
::::  ....
::::::....
::::  ....
::::   \./
level 0
/..\
....
....ee
....
\../
mark foe 1,3 8,1,1
mark guard 6,2,1
");
			texts.Add(@"room Fallen Vault
role Normal
style Cavern
form Cave
about The roof of one cave was the floor of the next. Most of it now lies on the ground below.
level 1
 /....\
..!::...
::::::_.
::::::..
:::::::/
level 0
 /....\
...##...
^......
^......
.......
mark foe 4,2 5,4
mark lookout 7,1,1
");
			texts.Add(@"room Horseshoe
role Normal
style Cavern
form Cave Open
about A cave bent round a mass of rock. Its two ends are close, and one is a man's height above the other.
level 1 air
level 0
/.......\
.........
...   ...
...    ss
...   222
\./
mark foe 1,3 4,1
mark lookout 7,4
stretch x 4 0-2
");
			texts.Add(@"room Stone Arch
role Normal
style Cavern
form Cave Open
about An arch of rock the water left crosses the cave corner to corner. One can walk over it and under it.
level 1
..:::::
:..::::
::.:::::
 :....::
  :::...
level 0
.......
.......
...<<...
 .......
  ......
mark foe 2,2 6,1
mark guard 4,3,1
");
			texts.Add(@"room Dripstone Shelves
role Normal
style Cavern
form Cave Open
about Shelves of dripstone, each a little higher than the last, climb along the wall of the cave.
level 1
::::::..
:::::::.
:::::::_
:::  :::
 ::::::
level 0
.e1e2e
........
........
...  ...
 \..../
mark foe 3,2 1,3
mark lookout 7,0,1
");
			texts.Add(@"room Crystal Nest
role Key Treasure Secret
style Cavern
form Cave
about A low round cave with a cleft in its far wall, and in the cleft, up two steps, whatever is worth having.
level 1 air
level 0
  222
   n
 /...\
.......
.......
 \.../
land Statue 2,4 s 1
mark key 3,0
mark chest 2,0
mark guard 3,3
");
			texts.Add(@"room Island of Bones
role Key Normal
style Cavern
form Cave Open
about A lake with an island in it. The water is only ankle deep; what lived on the island did not know that either.
level 1 air
level 0
  ....
 .~~~~.
.~~e1~~.
.~~~1~~.
 .~~~~.
  \../
land BonePile 4,3 s 1.6
mark key 4,2
mark guard 1,2 6,3
");
			texts.Add(@"room Den of Columns
role MiniBoss
style Cavern
form Cave Open
about A den with two columns of rock in it. One never sees all of what lives here at once.
level 1 air
level 0
  /.\
/.....\
.. ....
.... ..
 \s../
  22
pier 3,1 4,1 1,3 6,3
mark boss 4,2
mark foe 2,5
");
			texts.Add(@"room Brood Shelf
role MiniBoss
style Cavern
form Cave Open
about A shelf runs along the back wall, and what guards it comes down from there. One stub of rock is all the cover there is.
level 1 air
level 0
 22222
/n...n\
... ...
.......
 \.../
pier 1,3 6,3 2,4 5,4
mark boss 2,3
mark lookout 3,0
");
			texts.Add(@"room Hall of the Deep
role Boss
style Cavern
form Cave Open
about The cave opens out all at once. Columns hold the roof, and on either side a ledge as high as a man looks on.
level 1 air
level 0
   /EE\
 /......\
/........\
2........2
2........2
n........n
..........
 \..DD../
pier 4,3 6,3 3,6 7,6
mark boss 4,5
mark foe 0,3 9,3
");
			texts.Add(@"room Drowned Sinkhole
role Boss
style Cavern
form Cave Open
about Open to a hole in the roof far above. One comes in on the lip, sees the pool and what waits in it, and goes down a slope of rubble.
level 1
  ::::::
 ::::::::
::::::::::
::::::::::
::::::::::
::::::::::
 ::::::::
  ::::::
   _.._
   .DD.
level 0
  /.EE.\
 /......\
..........
...~~~~...
...~~~~...
..........
 \..vv../
  \.vv./
pier 4,3 6,3 2,4 8,4
mark boss 4,4
");
			texts.Add(@"room Worm Stair
role Passage
style Cavern
form Cave
about Something bored its way up through the rock here, once round and a storey higher.
level 1
:::::
:   :
:   :
:   :
  ...
level 0
.e1e2
.   s
.   3
.   s
..
");
			texts.Add(@"room The Low Den
role Boss
style Cavern
form Cave Open
about A small cave with a shelf at its back, trodden flat by whatever sleeps on it.
level 0
/..22\
...nn.
D.....
D....D
......
\DD./
level 1 air
pier 1,3 3,4 5,4
mark boss 3,3
mark lookout 4,0
");
		}
	}
}
