using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Temples and royal tombs: an axis, steps, one chamber inside another, and a way that winds round what it leads to.</summary>
		static partial void AddMonument(List<string> texts)
		{
			texts.Add(@"room Obelisk Court
role Start
style Monument
form Built Open
about Two obelisks on their feet of stone, and the gate straight ahead between them.
level 0
/...\
1...1
.....
\.../
level 1 air
land Obelisk 0,1 e 1.2
land Obelisk 4,1 w 1.2
mark guard 1,0 3,0
room Processional Stair
role Start Passage
style Monument
form Built Open
about A stair as broad as the room goes down between two sitting kings.
level 1
/.\
...


:::
:::
:::
level 0


^^^
^^^
...
1.1
...
land Statue 0,5,0 e 1.4
land Statue 2,5,0 w 1.4
room Hall of Columns
role Hub
style Monument
form Built
weight 1.5
about A forest of columns with a high bright nave down the middle, and the god at the end of it.
level 1
  :::
  :::
  :::
  :::
  :::
  :::
  :::
  :::
level 0
/.....\
.......
.......
.......
.......
.......
.......
\...../
pier 2,2 5,2 2,4 5,4 2,6 5,6
land Statue 3,0 s 2.2
mark foe 0,3 6,5
room Stepped Shrine
role Hub
style Monument
form Built Open
about A small stepped pyramid fills the court. Every door is behind some side of it, and from its top one sees them all.
level 0
/.....\
.11s11.
.12221.
.12221.
.12221.
.11n11.
\...../
level 1 air
land Altar 3,3 s 1.5
mark lookout 2,2
mark foe 0,3 6,3
room The Chamber Within
role Normal
style Monument
form Built
about The way winds all round a closed chamber before it finds the one door in.
level 0
.......
.     .
. ... .
. ... .
.  .  .
.......
land Sarcophagus 3,2 s 1.3
mark chest 2,2
mark foe 0,3 6,2
room Stair of Offerings
role Normal
style Monument
form Built Open
about Two broad flights with a landing between go up to the inner door, past what others have brought.
level 1
.....
.....
 :::
 :::
:::::
:::::
level 0


 nnn
 222
.nnn.
.....
land Statue 0,4,0 s 1.4
land Statue 4,4,0 s 1.4
mark guard 1,1,1 3,1,1
room False Tomb
role Normal Key
style Monument
form Built
about A straight hall leads to a grave with nobody in it. The real doors are at its sides.
level 0
.....
.....
 ...
 ...
  .
land Sarcophagus 2,1 s 1.4
mark key 2,0
mark foe 0,0 4,0
room Broken Colonnade
role Normal
style Monument
form Built Open
about Half of the hall has slipped away from the other half, columns and all.
level 0
....
......
.#....
  ....
pier 2,1 4,2
stretch x 4 0-1
mark foe 3,1
room Serdab
role Normal Key
style Monument
form Built
about A cross-shaped cell about one great column. Whoever sits in an arm sees two others.
level 0
 ..
....
....
 ..
pier 2,2
mark foe 1,0
mark key 2,3
room Sphinx Walk
role Normal Passage
style Monument
form Built Open
about Beasts of stone on both sides, so close that one has to look each of them in the face.
level 0
1.1
...
...
1.1
...
...
level 1 air
stretch z 2 0-1
land Statue 0,0 e 1.5
land Statue 2,0 w 1.5
land Statue 0,3 e 1.5
land Statue 2,3 w 1.5
mark foe 1,1
room Cenotaph Pool
role Key Rest
style Monument
form Built Open
about A square pool round one column, and the sound of water where there should be none.
level 0
/..\
.~~.
.~~.
\../
pier 2,2
mark key 1,1
room Shelf Tomb
role Key Treasure Secret
style Monument
form Built
about A steep step up to a shelf in the end wall, and what was put there on it.
level 0
 2
 n
...
...
level 1 air
land Statue 0,2 e 1.3
mark key 1,0
mark chest 1,0
room Judge's Dais
role MiniBoss
style Monument
form Built Open
about The judge sits in the middle of the room, high enough to look down on everybody who comes to be judged.
level 0
 /..\
/....\
.e22w.
\..../
 \../
level 1 air
pier 2,1 4,1 2,4 4,4
mark boss 2,2
land Throne 3,2 s 1.4
room Hall of the Two Paths
role MiniBoss
style Monument
form Built
about A high terrace across the end of the hall with a stair at each end of it, and columns below to be hunted among.
level 0
222222
n....n
......
......
\..../
level 1 air
pier 2,2 4,2 1,4 3,4 5,4
mark boss 3,3
mark lookout 3,0
room The Sun Court
role Boss
style Monument
form Built Open
about One walks in on the axis of everything: four columns, two kings at the sides, and beyond the fight the stair to the sun door.
level 1
   EEE


:::::::::
:::::::::
:::::::::
:::::::::
:::::::::
:::::::::
:::::::::
level 0

   ^^^
   ^^^
/.......\
.........
.........
1.......1
.........
.........
\..DDD../
pier 3,5 6,5 3,8 6,8
land Statue 0,6,0 e 2
land Statue 8,6,0 w 2
mark boss 4,6
room The Upturned Pyramid
role Boss
style Monument
form Built Open
about One comes in at the top and goes down, step and terrace and step, to the floor where the fight is. The way on is at the very bottom.
level 1
::::::::
::::::::
::::::::
::::::::
::::::::
::::::::
   ::
  .DD.
level 0
/..EE..\
........
........
........
...ss...
22222222
   ss
pier 2,2 6,2 2,4 6,4
mark boss 4,1
mark lookout 0,5 7,5
room Rising Gallery
role Passage
style Monument
form Built
about A low way in, and then a gallery that goes up and up, with somebody of stone in every niche.
level 1
   :
:::::..
   :
level 0
   2
..e2e
   2
land Statue 3,0,0 s 1.3
land Statue 3,2,0 n 1.3
stretch x 0 0-2
room Causeway
role Passage Normal
style Monument
form Built Open
about A dry way over black water. It is not deep; it only looks it.
level 0
.~~~~.
.e11w.
.~~~~.
level 1 air
stretch x 3 0-2
mark foe 2,0 3,2
room The Burning Disc
role Boss
style Monument
form Built Open
about A round chamber for one ray of light. Two pillars stand before the step the god is spoken to from.
level 0
oo...oo
o.222.o
..nnn..
D.....D
D.....D
o.....o
ooDDDoo
level 1 air
pier 1,2 6,2 2,5 5,5
mark boss 3,4
mark lookout 3,1
");
		}
	}
}
