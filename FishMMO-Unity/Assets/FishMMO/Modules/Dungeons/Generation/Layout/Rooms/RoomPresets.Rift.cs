using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>A chasm and what crosses it: bridges, broken ones, ledges on both sides.</summary>
		static partial void AddRift(List<string> texts)
		{
			texts.Add(@"room Ravine Mouth
role Start
style Rift
form Cave Open
about A bent ravine. One comes in on a shelf above it and sees the way on, round the corner and far below.
level 1
...
.._::::
..:::::::
  :::::::
     ::::
level 0

   ....
  ww.....
  .......
     .../
mark foe 6,2
land CampfireRing 0,0,1 s 1
");
			texts.Add(@"room Broken Crossing
role Start Normal
style Rift
form Built Cave Open
about The bridge broke long ago. Its two stubs still reach for each other, and there is a stair down on this side and one up on that.
level 1
 .....
:::_:::
:::::::
:::_:::
.......
 \.../
level 0

....<<.
..#....
.>>....
mark foe 5,2
mark lookout 3,1,1
");
			texts.Add(@"room Three Crossings
role Hub
style Rift
form Built Cave Open
weight 1.5
about A chasm with a stream in it and a road on either brim. One bridge stands, one has lost its middle.
level 1
/.........
..........\
::.::::_:::
::.::::::::
::.::::_:::
...........
 \......../
level 0


....^......
~~~~^~~~~v~
.........v.
mark foe 6,4 1,2
mark guard 2,3,1
mark lookout 7,1,1
stretch x 5 0-2
");
			texts.Add(@"room The Great Rift
role Hub
style Rift
form Cave Open
about A rift three storeys deep. This wall has its ledge, that wall another a storey higher, and one bridge joins them through a hole in the rock.
level 2
   :::
 :::::..
::::::...
::::::...
::::::...
:::::::..
:::::::..
 :::::../
   :::
level 1
   :::
 ..:::
.._:::
...:::.
.........
...:::v
...:::v
 ..:::
   :::
level 0
   ...
   <<.
   ...
   ~~~
   ~~~
   ~~~
   ...
   ...
   ...
mark foe 4,6 1,5,1
mark guard 4,4,1
mark lookout 6,2,2
");
			texts.Add(@"room Opposite Ledges
role Normal
style Rift
form Cave Open
about A ledge on either wall, neither over against the other, and nothing between them but the floor of the gully.
level 1
_.....
::::::::
::::::::
::::::::
  ....._
level 0

.....^..
..v..^..
..v.....
mark foe 3,2 7,2
mark lookout 2,0,1 6,4,1
stretch x 4 0-2
");
			texts.Add(@"room Climbing Tube
role Normal Passage
style Rift
form Cave
about A tube the lava left, twice bent and climbing all the way, so one never sees more than the next bend.
level 1
::::::
::::::
::  ::
::  ::
    :::...
    :::../
level 0
/.e111
..e111
..  11
\.  ss
    22e
    22e
mark foe 4,1 5,5
mark guard 7,4,1
");
			texts.Add(@"room Chasm Elbow
role Normal
style Rift
form Cave Open
about The chasm turns a corner round a high spur of rock. Whoever holds the spur sees both ways.
level 1
:::...\
:::....\
:::_....
:::..__.
::::::::
::::::::
::::::::
level 0
/..
...
...
...
.......^
..~~~..^
\.......
mark foe 1,2 4,6
mark lookout 3,3,1
");
			texts.Add(@"room Slot Canyon
role Normal
style Rift
form Cave Open
about Three cells wide and three storeys deep. The way goes down one wall, over to the other, and down again.
level 2
...
.:_
:::
:::
:::
:::
:::
:::
:::
level 1

:::
^::
^::
...
::.
:::
:::
:::
level 0

...
...
...
...
...
..^
..^
\..
mark foe 1,3 1,6
mark guard 1,4,1
mark lookout 0,0,2
stretch z 5 0-1
");
			texts.Add(@"room The Swell
role Normal Rest Treasure
style Rift
form Cave Open
about Here the tube swells to a chamber as round as a drop, with a back of cooled rock down its middle.
level 1 air
level 0
oo....oo
o......o
.e2222w.
o......o
oo....oo
mark foe 2,3 5,1
mark chest 4,2
mark lookout 3,2
");
			texts.Add(@"room Far Ledge
role Key Normal
style Rift
form Built Cave Open
about What one came for lies in plain sight on the other side. The way to it goes down first.
level 1
/.::::.\
D_::::..
D.::::..
D.::::_.
\.::::./
level 0
  ....
  <<..
  ....
  ..>>
  .DD.
mark key 7,2,1
mark guard 6,2,1
mark foe 4,0
");
			texts.Add(@"room Hanging Rock
role Key Treasure
style Rift
form Cave Open
about A pillar of rock stands in the chasm with something on top of it, and a single path leads out to it.
level 1
 :::::
:::::::
::_..::
::...::
:::.:::
:::.:::
 .....
level 0
 /...\
.......
..   ..
..   ..
.....v.
.....v.
land Altar 3,2,1 s 1.2
mark key 2,3,1
mark chest 4,3,1
mark guard 3,5,1
mark foe 1,1
");
			texts.Add(@"room Long Gully
role MiniBoss
style Rift
form Cave Open
about Two ribs of rock stand out into a narrow gully. Behind them runs a shelf, and from the shelf one can drop on whoever hides there.
level 1 air
level 0
2222.....
.n. . ...
.........
  .....
pier 7,2 3,3 6,3
mark boss 5,2
mark lookout 0,0
");
			texts.Add(@"room Broken Span
role MiniBoss
style Rift
form Built Cave
about The floor has gone out of the middle. Two narrow edges join what is left, and below there is one stair back.
level 1
  ...
.. . ..
..._...
.:::::.
.......
 .....
level 0



 ...>>
pier 3,5,1 4,5,1
mark boss 3,1,1
mark foe 3,5,1
");
			texts.Add(@"room Sundered Floor
role Boss
style Rift
form Cave Open
about One looks down on all of it from a shelf at the narrow end. The floor below widens, bends and is gone behind the last pillar.
level 1
     :::::
/..  :::::::
D..::::::::::
D..:::::::::::
\..  :::::::::
      :::::::
        ::
level 0
     /...\
     ......\
   <<........
   <<........E
     ........E
      ..ss../
        22
pier 6,2 8,2 6,4 8,4 10,4
mark boss 9,3
mark lookout 8,6
");
			texts.Add(@"room Two Crossings
role Boss
style Rift
form Built Cave Open
about A burning cleft cuts the arena in two. Two broad bridges cross it, and what lives here knows both.
level 2 air
level 1
  /EEE\
 /.....\
..._._...
..:::::..
..._._...
.........
 \...../
  \DDD/
level 0



  ~~.>>
pier 3,1,1 6,1,1 1,5,1 8,5,1 4,6,1 5,6,1
mark boss 4,5,1
mark foe 4,1,1
");
			texts.Add(@"room Crossing Ways
role Passage Normal
style Rift
form Built Cave Open
about A road runs along the bottom, another crosses over it on a bridge, and one stair joins the two.
level 1
   ...
::::.::::
::::.::::
::::.::::
   ...
level 0

/.......\
..>>.....
\......./
mark guard 4,2,1
mark foe 6,2
stretch x 6 0-2
");
			texts.Add(@"room Cleft Stair
role Passage
style Rift
form Cave
about A crack in the rock just wide enough for steps: up, round, and up again.
level 2
  ...
    :
    :
   ::
    :
level 1

    n
    n
   ..
::::.
::
level 0



 
..ee
..
");
			texts.Add(@"room The Near Edge
role Boss
style Rift
form Cave Open
about The last firm ground before the gap: a shelf, a slope and three teeth of rock.
level 0
2222...
nnnn...
.......
D......
D.....D
 .DDD./
level 1 air
pier 2,3 4,3 4,5
mark boss 3,3
mark lookout 0,0
");
		}
	}
}
