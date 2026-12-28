using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Ground under the sky: banks, rocks and shallows make the shape, for no wall there can be cut or curved.</summary>
		static partial void AddOpen(List<string> texts)
		{
			texts.Add(@"room Trailhead
role Start
style Any Cavern Court Fortress
form Open
about The track comes in under a bank where others have camped, and forks round a corner of it.
level 1 air
level 0
..
...
 ....
 .....
  22w....
  222 ...
   2   ..
land CampfireRing 2,3 s 1
mark foe 7,5
mark lookout 2,5
");
			texts.Add(@"room Road's End
role Start
style Any Rift Shaft
form Open Cave
about The road stops at the edge of a drop. A ramp goes down along the bank, and most of what is below can be seen first.
level 1
 ..
...:::
..::::::
 .::::::
  :::::
   ::
level 0

   <<.
  ......
  ......
  .....
   ..
land BannerPole 0,1,1 e 1
mark foe 6,3,0
");
			texts.Add(@"room Landing Place
role Start
style Any Drowned Cavern
form Open Cave
about A strand with water up to it on one side. Whoever landed here before drew nothing up behind him.
level 0
   ...
 .....
....~~
...~~~
..~~~~.
 ....~..
   ....
land Barrel 2,1 s 1
mark foe 6,5
");
			texts.Add(@"room Island Hollow
role Hub
style Any Drowned Cavern
form Open Cave
weight 1.5
about A pool lies in the hollow with an island in it, and everything here goes round the pool or through it.
level 1 air
level 0
      ...
   .......
 ..~~~~..
..~~e1~~..
..~~11~~~.
...~~~~...
 ........
  ....
 ...
 ..
land Obelisk 4,4 s 1.6
mark lookout 5,4
mark foe 2,2 7,6
");
			texts.Add(@"room Round the Tor
role Hub
style Any Rift Fortress Shaft
form Open
weight 1.5
about Ways from every side meet at the foot of a tor, and none of them sees where the others go.
level 1 air
level 0
   ....
 ........
...333.....
.. 3333ww..
.. 3333....
...33....
     ..
    ....
    ..
mark lookout 4,3
mark foe 1,2 7,5
");
			texts.Add(@"room Terraced Bowl
role Hub
style Any Court Shaft
form Open
weight 1.5
about Somebody cut seats into the banks once, and what they came to see was in the bowl.
level 1 air
level 0
  22  22
 22w..e22
 22.....22
..........
...........
 .........
  1w....e1
  11...e11
     ...
mark lookout 2,1 8,2
mark foe 5,3 4,6
");
			texts.Add(@"room Four Winds
role Hub
style Any Rift Court Fortress
form Open
weight 1.5
about Four ways cross here, no two of them in line, between rocks that stand like doorposts.
level 0
    ...
    ....
 ........
..........
..........
 ........
  ....
  ...
   ..
pier 4,3 7,3 4,6 7,5
land Obelisk 5,4 s 1.8
mark foe 1,3 7,4
");
			texts.Add(@"room Heather Bank
role Normal
style Any Cavern Court
form Open
about A bank on the high side of open ground, with one easy way up.
level 1 air
level 0
 2222
 2nn2..
..........
...  ..#...
       ...
mark lookout 2,0
mark foe 8,3
");
			texts.Add(@"room Dry Streambed
role Normal
style Any Rift Drowned
form Open Cave
about The bed of a stream that went elsewhere. It winds, and a bank stands over each bend.
level 1 air
level 0
11...
1w....
 ....111
  ...e11
 .....1
.....
....
 ..
mark lookout 0,0 7,2
mark foe 2,5
");
			texts.Add(@"room Reed Pond
role Normal
style Any Drowned Cavern
form Open Cave
about A pond with a crooked shore. The dry way round is the long one.
level 0
 ...
..~..
.~~~....
 .~~ .~~..
  .....~~.
     .~~..
      ...
mark foe 5,2 7,6
");
			texts.Add(@"room Split Tor
role Normal
style Any Rift Fortress
form Open
about A tor with a cleft of steps up one side, a good place to see from and to be seen on.
level 1 air
level 0
      ..
 ........
..ee33...
... 33 ..
..  333..
     ....
land BrokenColumn 7,4 s 1
mark lookout 5,4
mark foe 1,3 7,1
");
			texts.Add(@"room Boulder Field
role Normal
style Any Cavern Rift Shaft
form Open Cave
about Boulders as tall as a house, dropped wherever the ice let go of them.
level 0
 ....
......
 .......
 ........
  .......
    ....
pier 3,1 3,3 6,3 5,4 7,5
mark foe 1,1 7,4
");
			texts.Add(@"room Sheep Steps
role Normal
style Any Court Cavern
form Open
about The hillside has slipped down in three shelves, each with a worn place to climb it.
level 1 air
level 0
  ..222
...1222
.e11n1
...111.
.......
 ....
  ..
mark lookout 5,0
mark foe 4,4
");
			texts.Add(@"room Cairn Rise
role Normal
style Any Fortress Court
form Open
about Two fields with the walls between them half fallen. Each wall hides whoever is behind it.
level 0
.....
......
 .....
   ...
   .....
  .......
   .....
low 1,1,s 2,1,s 4,3,s 5,4,s
land Gravestone 0,0 s 1
mark foe 4,1 4,6
");
			texts.Add(@"room Bent Strand
role Normal
style Any Drowned Rift
form Open Cave
about A strand bends round a cove. The straight way across is wet to the knee.
level 0
     ...
   .....
  ...~~~
 ...~~~~
 ..~~~~.
 ..~~~..
  ......
   ...
mark foe 6,1 5,6
");
			texts.Add(@"room Goat Ledge
role Normal
style Any Rift Shaft Cavern
form Open Cave
about A ledge winds along the rock above the ground. Going down is a jump, coming up a walk.
level 1
   ____.
 .__::::
 :::::::
 :::::::
  :::::
   ::
level 0

    ...^
 ......^
 .......
  .....
   ..
mark lookout 2,1,1
mark foe 3,3,0
");
			texts.Add(@"room Standing Stones
role Normal
style Any Court Drowned
form Open
about A ring of stones on level ground, older than any wall in the place and in better order.
level 0
   ...
 ......
........
.........
 .......
  .....
    ..
pier 3,2 6,2 3,4 6,4
land Gravestone 4,2 s 1.6
mark foe 1,3 7,3
");
			texts.Add(@"room Bent Gully
role Passage
style Any Rift Cavern Shaft Drowned
form Open Cave
about A gully with two bends in it. One never sees more than half the way.
level 0
...
 ...
  ..
  ...
 ...
 ..#
 ...
  ...
mark foe 2,5
");
			texts.Add(@"room Path over the Drop
role Passage
style Any Rift Shaft Cavern
form Open Cave
about The path keeps to the edge until the edge is gone. Whoever slips finds the way back up at the near end.
level 1
.___
:::___
:::::__.
::::::::
 ::::::
level 0

^..
^....
........
 ......
mark guard 6,2,1
mark foe 4,3,0
");
			texts.Add(@"room Stepping Stones
role Passage
style Any Drowned Cavern Court Rift
form Open Cave
about Flat stones lie in the shallows, each a stride from the last, and somebody has set them there.
level 0
...
.~~.
~~.~~
 ~~~.~
  ~.~~~
   ~~~..
    ....
mark foe 5,6
");
			texts.Add(@"room Cutting
role Passage
style Any Fortress Shaft Rift
form Open
about The way was dug through a hill. From the bank on either side one looks down on whoever uses it.
level 1 air
level 0
 2222
.n222...
.........
.........
  ..s222
   2222
mark lookout 3,1 6,4
mark guard 4,2
");
			texts.Add(@"room Fallen Trunk
role Passage
style Any Cavern Court Drowned
form Open Cave
about Something as thick as a tower came down across the path. One squeezes by at the end of it.
level 0
....
 ....
 ....
  ....
   ...
   ..
land FallenColumn 2,2 e 2
mark foe 4,4
");
			texts.Add(@"room Goat Track
role Passage
style Any Rift Shaft Fortress
form Open
about A track goes up the slope, turns on a shelf and goes on up. The slope beside it is all loose stone.
level 1
 ....
.. ..:::
   ::::::
  ::::::
  ::::
level 0

     <<.
   ......
  ##....
  ###.
mark guard 0,1,1
mark foe 4,3,0
");
			texts.Add(@"room The Ford
role Passage
style Any Drowned Court Fortress
form Open
about The road goes down into a stream and up again on the other side, a little farther along than one would like.
level 0
 ..
....~~
...~~~
..~~~..
 ~~~....
 ~~....
    ..
mark foe 5,4
");
			texts.Add(@"room Hollow Way
role Passage
style Any Court Fortress Drowned
form Open
about So many have walked here that the road lies lower than the fields. There is a recess at the bend, for letting others by.
level 1 air
level 0
 ..
 ..11
 ..n1
.....
 ......
  .....
   1w..
    ...
    ..
mark lookout 4,1
mark foe 5,5
");
			texts.Add(@"room Wolf Hollow
role MiniBoss
style Any Cavern Rift
form Open Cave
about A trampled hollow with rocks about it and a low bank at the back. Nothing that lies here lies in the open.
level 1 air
level 0
   ..
 .....
.....22
....e22
 .....
  ...
pier 4,1 3,3
mark boss 4,2
mark lookout 6,2
");
			texts.Add(@"room Trampled Ring
role MiniBoss
style Any Court Fortress
form Open
about Its feet have worn a ring into the grass round a heap of rock. Up on the bank there is grass still.
level 1 air
level 0
 22..
.22...
.nn...
.... .
 .....
  ...
pier 2,1 4,1 3,4
mark boss 4,2
mark lookout 1,0
");
			texts.Add(@"room The Eyot
role MiniBoss
style Any Drowned Cavern
form Open Cave
about An eyot of rock in shallow water. What guards the place wades as easily as it walks.
level 1 air
level 0
  ..
 ..~~.
..~ ~~
.~~~~.
 ..~..
 22w..
 22
pier 2,2 5,4
mark boss 4,3
mark lookout 1,6
");
			texts.Add(@"room Cut Bank
role MiniBoss
style Any Rift Shaft Fortress
form Open
about The slope was cut away for its stone, and three blocks of it were never fetched.
level 1 air
level 0
 ...
.....
... ..
.....11
 ....n1
  ....
pier 1,2 3,4 4,4
mark boss 2,2
mark lookout 6,3
");
			texts.Add(@"room The High Moor
role Boss
style Any Rift Cavern Fortress
form Open
about Bare ground on the top of everything, with four rocks on it and a bank along the wind side.
level 1 air
level 0
    EEE
  .......
 .........
.........22
........e22
........e22
  .......
  .....
   DDD
pier 4,4 7,4 5,7 6,7
mark boss 5,4
mark lookout 9,3
");
			texts.Add(@"room The Tarn
role Boss
style Any Drowned Cavern Shaft
form Open Cave
about Dark water in a bowl of rock, no deeper than a boot. It lies in the middle, where the water has gone warm.
level 1 air
level 0
       EE
 222.....
 .nn......
.......~..
...~~~~~..
 .~~~~~~.
..~~~~..
 .~~~...
  ...
  DDD
pier 4,4 6,4 3,7 7,7
mark boss 5,4
mark lookout 1,1
");
			texts.Add(@"room The Moot Hill
role Boss
style Any Court Fortress Monument
form Open
about Judgement was given here from the hill, before the people standing round. The stones they stood by are left.
level 1 air
level 0
     EE22
    ...nn..
 ..........
..........
.........
 .......
  .......
 ......
 DDD
pier 5,4 6,4 4,6 7,6
mark boss 6,5
mark lookout 8,0
");
			texts.Add(@"room Hilltop Cairn
role Key Normal
style Any Rift Shaft Fortress
form Open
about A hill with a cairn on it, and in the cairn what somebody did not want found. It can be seen for miles.
level 1 air
level 0
.....
.......
 .. ....
  333...
  333ww.
  33
land BonePile 2,4 s 1.2
mark key 3,4
mark guard 5,3
mark foe 1,1
");
			texts.Add(@"room Under the Bank
role Treasure Secret Key
style Any Cavern Court Drowned
form Open Cave
about A hollow behind a bank, dry and out of the wind. The chest is on the bank, for want of a lock.
level 1 air
level 0
  .22
...n2
.....
 ...
 ..
mark chest 4,0
mark key 4,0
mark guard 1,2
");
			texts.Add(@"room Sheltered Camp
role Rest
style Any Cavern Court Rift
form Open
about Three sides of it are bank, and there is wood by the ashes. It is the first place in a long time where nothing looks down on one.
level 1 air
level 0
 111
 1n1..
......
....
 ...
 ....
   ..
land CampfireRing 1,3 s 1
land Bedroll 5,1 w 1
");
			texts.Add(@"room Spring Head
role Rest Key
style Any Drowned Court
form Open Cave
about Clean water comes out from under a stone and runs away through the grass.
level 0
 ...
..~..
.~~~.
 ..~~.
  ...
land Statue 2,0 s 1.2
mark key 2,1
mark guard 4,3
");
		}
	}
}
