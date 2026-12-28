using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Halls the water has taken: basins, causeways, islands, sunken floors.</summary>
		static partial void AddDrowned(List<string> texts)
		{
			texts.Add(@"room Flooded Steps
role Start
style Drowned
form Built Cave Open
about Broad steps lead down from the door into a hall that has gone under. The water stops at one's ankles, today.
level 1
:::::::
:::::::
:::::::
:::::::
  :::
  :::
 .....
 \.../
level 0
/.....\
.~~~~~.
.~~~~~.
.......
  sss
  sss
land Statue 3,1 s 1.4
mark foe 5,2
stretch x 3 0-2
");
			texts.Add(@"room Tide Pool
role Start Rest
style Drowned
form Built Cave Open
about A round basin with a stage of dry stone in it, reached by two steps.
level 1 air
level 0
oo..oo
o~~~~o
.~22~.
o~nn~o
oo..oo
mark foe 1,1
mark lookout 2,2
");
			texts.Add(@"room Drowned Court
role Hub
style Drowned
form Built Cave Open
weight 1.5
about The court is a lake now. Its galleries are dry, and a causeway runs from side to side through a tower that stands in the middle.
level 1
..........
.::::::::.
.:::..:::.
..........
.:::..:::.
.::::::::.
.::::::::.
\..    ../
level 0

 ~~~~~~~~
 ~~~  ~~~
 ~~~  ~~~
 ~~~  ~~~
 <<.~~.>>
 ~~~~~~~~
mark foe 2,2 7,6
mark guard 4,3,1
mark lookout 0,1,1
stretch x 4 0-1
");
			texts.Add(@"room Dome of the Tide
role Hub
style Drowned
form Built Cave
about Four causeways meet under a dome at the feet of somebody the water has not dared to touch.
level 2 air
level 1 air
level 0
xoo...oox
o~~~.~~~o
o~~~s~~~o
.~~222~~.
..e222w..
.~~222~~.
o~~~n~~~o
o~~~.~~~o
xoo...oox
land Statue 4,4 s 2.5
mark foe 2,2 6,6
mark guard 3,3
");
			texts.Add(@"room Sunken Nave
role Normal
style Drowned
form Built Cave
about Two rows of piers stand in black water before a round apse. Half of a gallery still hangs on the wall.
level 1
..__.
::::::::
::::::::
::::::::
::::::::
::::::::
level 0

.n~~~.oo
.n~~~~.o
..~~~~..
.~~~~~.o
..~~~.oo
pier 3,3 5,3 3,5 5,5
mark foe 6,3 3,4
mark lookout 3,0,1
");
			texts.Add(@"room The Overflow
role Normal
style Drowned
form Built Cave Open
about The upper basin is full and runs over its lip into the lower one. So can whoever is in a hurry.
level 1
/..:::
.~_::::
.~_:::::
.~_:::::
\..::::
level 0
   ..\
   ~~~.
   ~~~~.
   ~~~~.
   <<..
mark foe 4,2 6,3
mark lookout 1,2,1
");
			texts.Add(@"room The Cistern
role Normal
style Drowned
form Built Cave
about Water from wall to wall, piers standing in it, and one dry landing in a corner.
level 1 air
level 0
 ~~~~~
~~~~~~~
~~~~~~~
~~~~~~~
~e11w~~
 111
pier 2,1 5,1 2,3 5,3
mark foe 1,2 5,2
mark guard 2,5
");
			texts.Add(@"room Wrecked Hall
role Normal
style Drowned
form Built Cave
about Half of the upper floor is still up there, with a hole in it. The rest of the hall is under water.
level 1
....
..!.
....:::
:::::::
:::::::
:::
level 0
....
....
~~~~...
^~~~~~.
^~~~~~/
.~.
mark foe 4,3 1,0
mark lookout 3,2,1
");
			texts.Add(@"room Tiered Pool
role Normal Rest
style Drowned
form Built Cave Open
about Low tiers like the seats of a theatre, and on the stage only water.
level 1 air
level 0
 22222
.n111n.
..~~~..
..~~~..
\.~~~./
  ~~~
mark foe 1,3 4,4
mark lookout 3,0
");
			texts.Add(@"room Bell of Air
role Key Secret Treasure
style Drowned
form Built Cave
about The floor ends at a lip over dark water. What was lost here still lies at the bottom, under the last of the air.
level 1
...:::
.._:::
...:::
    ::
level 0
   ~~\
   ~~~
   <<.
    ./
mark key 4,0
mark chest 5,1
mark guard 1,1,1
");
			texts.Add(@"room The Font
role Key Rest
style Drowned
form Built Cave
about A round basin before an altar. Three steps, no more, and the water would have had it too.
level 1 air
level 0
oo.oo
o~~~o
.~~~.
.sss.
 222
 222
land Altar 2,5 n 1.4
mark key 1,5
mark guard 3,4
mark foe 2,1
");
			texts.Add(@"room The Shallows
role MiniBoss
style Drowned
form Built Cave Open
about Two stumps of wall stand in the shallows. The only dry floor is behind whoever waits here.
level 1 air
level 0
 ~~~~~
~~ ~ ~~
~~~~~~~
.s~~~s.
 22222
pier 3,3 4,3
mark boss 3,2
mark lookout 3,4
");
			texts.Add(@"room Drowned Altar
role MiniBoss
style Drowned
form Built Cave
about The altar stands dry in its niche, three steps over the water, and what prays there turns round slowly.
level 1 air
level 0
  222
  nnn
/~...~\
~~ ~ ~~
~~~~~~~
 \~~~/
land Altar 3,0 s 1.4
pier 1,3 6,3 3,5 4,5
mark boss 3,4
");
			texts.Add(@"room The Sunken Throne
role Boss
style Drowned
form Built Cave Open
about Straight ahead, over a sheet of water, three broad steps and a throne. The one who sat on it is not on it.
level 1 air
level 0
   222
/..nnn..\
.........
E~~~~~~~.
E~~~~~~~.
.........
\......./
  \DDD/
land Throne 4,0 s 2
pier 3,3 6,3 4,6 5,6
mark boss 4,3
");
			texts.Add(@"room Leviathan Basin
role Boss
style Drowned
form Built Cave
about A round tank as wide as a square. One stands on the sill, sees something move under the water, and goes down a broad stair.
level 1
::::::::::
::::::::::
::::::::::
::::::::::
::::::::::
::::::::::
::::::::::
   _.._
   .DD.
level 0
xoo.EE.oox
o........o
o..~~~~..o
..~~~~~~..
o........o
o...vv...o
xoo.vv.oox
pier 4,2 6,2 2,4 8,4
mark boss 4,3
");
			texts.Add(@"room Weir Walk
role Passage
style Drowned
form Built Cave Open
about A dry walk through standing water, one step over it and no wider than it has to be.
level 1 air
level 0
/~~~~~~\
.e1111w.
\~~~~~~/
mark guard 4,1
mark foe 2,0
stretch x 4 0-3
");
			texts.Add(@"room The Siphon
role Passage Normal
style Drowned
form Built Cave
about The passage goes down, under and up again. Whatever gathers at the lowest place has gathered there.
level 1
..::::::..
..::::::..
    ::
level 0
  ww~~ee
  ww~~ee
    ~~
mark foe 4,2
mark guard 8,0,1
stretch x 4 0-2
");
			texts.Add(@"room The Small Basin
role Boss
style Drowned
form Built Cave Open
about A round basin still knee-deep in water, and the step its keeper dries off on.
level 0
oo22oo
o.nn.o
D~~~~D
D~~~~D
o~~~~o
ooDDoo
level 1 air
pier 1,2 5,2 2,4 4,4
mark boss 2,3
mark lookout 2,0
");
		}
	}
}
