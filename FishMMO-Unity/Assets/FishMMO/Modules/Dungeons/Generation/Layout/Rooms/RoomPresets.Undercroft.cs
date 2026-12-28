using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	public static partial class RoomPresets
	{
		/// <summary>Crypts and cellars: low vaults and niches close together, on and under one another, opening now and then on something tall.</summary>
		static partial void AddUndercroft(List<string> texts)
		{
			texts.Add(@"room Crypt Stair
role Start
style Undercroft
form Built Cave
about A landing at the top of a broad stair. The vault below is seen before one is in it.
level 1
/..\
....


::::
::::
level 0


 ^^
 ^^
....
\../
mark guard 0,4,0
room Barrow Mouth
role Start Rest
style Undercroft
form Built Cave
about A low throat opens on a round barrow with one grave under a shaft of light.
level 1

 :::
 :::
 :::
level 0
oo.oo
o...o
.....
o...o
oo.oo
  .
 ...
land Sarcophagus 2,2 s 1.2
room Tall Crypt
role Hub
style Undercroft
form Built Cave
weight 1.5
about The one tall room of the place: a nave with burial niches on both sides and a gallery over its west end.
level 1

..:::::::
..:::::::
..  :::::
level 0
 . . . .
.........
.........
..<<.....
 .   . .
land Sarcophagus 5,2 e 1.3
mark lookout 1,1,1
mark foe 6,1 3,1
room Bone Crossing
role Hub
style Undercroft
form Built Cave
about Four vaulted arms meet round an open bone pit. A stair comes up out of it, and more doors lie at the bottom.
level 1
   ...
  .....
...:::...
...:  ...
...:::...
  .....
   ...
level 0


  .....
  ..>>
  .....
land BonePile 2,2,0 e 1.6
mark foe 5,4,0
mark lookout 4,1,1
room Ribbed Vault
role Normal
style Undercroft
form Built Cave
about A long low vault on two rows of ribs, with shelves for the dead behind them.
level 0
 . . .
.......
.......
 . . .
pier 2,2 3,2 4,2 5,2
stretch x 6 0-1
mark foe 1,1 5,2
mark chest 3,0
room Broken Chapel
role Normal
style Undercroft
form Built Cave
about The floor of a small chapel has fallen into the crypt under it. One way down is the hole, the other a stair behind the last pews.
level 1
/.....\
..!!...
....  .
level 0

......
....>>
land Altar 0,2,1 s 1.3
mark foe 1,1,0 4,1,0
room Burial Shelves
role Normal
style Undercroft
form Built Cave
about A bent room with a raised shelf along its long wall, where the better families lie.
level 0
2222w.
......
..#
..
level 1 air
land Sarcophagus 0,0 e 1.1
mark lookout 2,0
mark foe 2,1
stretch z 3 0-1
room Charnel Ring
role Normal
style Undercroft
form Built Cave
about A low passage runs all round a block of walled-up graves; whatever lives here comes from both sides.
level 0
/....\
......
.   ..
.   ..
\..../
mark foe 0,2 5,3
room Twin Vaults
role Normal
style Undercroft
form Built Cave
about Two square cellars, one half over the other, with a stair through the wall between them.
level 1
     ...
:::  ...
     ...
level 0
...
...>>
...
mark foe 1,1,0
mark guard 5,1,1
room Robbers' Cut
role Normal
style Undercroft
form Built Cave
about Two square vaults that never belonged together. Robbers broke through the corner between them, and the rubble still lies there.
level 0
...
...
..#..
  ...
  ...
mark foe 0,0 4,4
room Squat Cloister
role Normal Rest
style Undercroft
form Built Cave
about A small square walk round two squat piers, with a seat in each niche.
level 0
 ...
.....
.....
 ...
pier 2,2 3,2
stretch x 2 0-1
mark foe 2,1
room Reliquary
role Key Treasure
style Undercroft
form Built Cave
about A round apse with a raised altar before it. What one came for lies on the step.
level 0
oooo
o..o
.22.
.nn.
....
level 1 air
land Altar 1,2 s 1.2
mark key 2,2
mark chest 2,2
mark guard 0,4
room Ossuary Cells
role Key Secret Treasure
style Undercroft
form Built Cave
about A passage between six little cells, and only one of them has anything in it but bones.
level 0
. . .
.....
. . .
mark key 4,0
mark chest 0,2
mark foe 2,0
room Warden's Crypt
role MiniBoss
style Undercroft
form Built Cave
about The warden walks round a tomb as high as they are; steps go up to its lid from both ends.
level 0
/....\
......
.e22w.
......
\..../
level 1 air
pier 1,1 5,1 1,4 5,4
mark boss 3,2
mark chest 2,2
room Bell Chapel
role MiniBoss
style Undercroft
form Built Cave
about A cross of low vaults under a bell shaft. The aisles hide the ringer until one is among them.
level 0
  222
...n...
.......
  ...
level 1 air
pier 2,2 5,2 3,3 4,3
mark boss 2,2
mark chest 2,0
room The Stepped Grave
role Boss
style Undercroft
form Built Cave
about One comes out on a brim and sees all of the grave below: the dead king's floor, the stepped shelves along it, the door behind.
level 2 air
level 1
::::::::
::::::::
::::::::
::::::::
:::  :::
:::  :::
........
\..DD../
level 0
/..EE..\
2......2
2......2
n......n
...vv...
...vv...
pier 3,2 5,2 2,4 6,4
mark boss 4,3
mark lookout 0,1,0
room Rotunda of the Dead
role Boss
style Undercroft
form Built Cave
about A round tomb under a dome. The first pier hides the grave until one steps round it; behind the last a broad stair climbs to the way out.
level 1
   EE
   ::
   ::
::::::::
::::::::
::::::::
::::::::
::::::::
::::::::
::::::::
::::::::
level 0

   nn
   nn
xoo..oox
o......o
o......o
........
........
o......o
o......o
xooDDoox
pier 4,5 2,7 6,7 4,9
mark boss 4,6
room Low Stair
role Passage
style Undercroft
form Built Cave
about A stair through the rock with a turn at the top and a niche at the foot.
level 1
     .
     .
     .
level 0
...>>
.
room Bone Bridge
role Passage
style Undercroft
form Built Cave
about A causeway without a wall, over a crypt that wants company.
level 1
 :::::
..___..
 ::  .
level 0
 .....
 .....
 ..>>
mark foe 2,0,0 4,1,0
room The Bone King's Table
role Boss
style Undercroft
form Built Cave
about A low cross of vaults, two pillars, and the slab where the king of the bones holds his supper.
level 0
 /22\ 
/.nn.\
......
D....D
D....D
\.DD./
level 1 air
pier 2,4 4,4
mark boss 2,3
mark lookout 3,0
");
		}
	}
}
