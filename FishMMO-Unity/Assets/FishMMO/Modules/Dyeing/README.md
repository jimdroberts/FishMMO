# Dyeing module

**Short description:** The dye merchant, who dyes any piece of equipment any color for a price and gives it its own colors
back for nothing, and the window for it.

| | |
|---|---|
| **Module id** | `dyeing` (`DyeingModule`) |
| **Assemblies** | `FishMMO.Dyeing`, `.Server`, `.Client`, `.Editor`, `.Tests` |
| **Depends on** | The core (items and their dye, currency, interactables); World Design and NPCs (editor only) |
| **Depended on by** | None |
| **Remove together with** | Nothing |

## How it works

1. A player uses a dye merchant (`DyeMerchant`). Its trigger runs `SendDyeMerchantBroadcastAction`, which sends the price for
   this player and opens the window (`UITKDyeMerchant`).
2. The player places an item from the bags, the equipment or the appearance slots. It stays where it is: the window keeps a
   reference to it.
3. The player picks a color in the shared color picker and presses Dye Now, or Reset Color.
4. `DyeingSystem` checks the request, charges, sets `Item.Dye`, saves the item's row and writes its slot again. The slot is
   what carries the dye to the owner and to everybody who sees them. Every request is answered (`DyeItemResultBroadcast`).

The price is `DyePrice` on the merchant's prefab, changed by the merchant's opinion of the customer as a shop's prices are.

## What stays in the core

The dye itself: `Item.Dye`, `ItemDye`, how it is saved, sent and traded, and `DyedGear`, which draws it.

## In the world

`DyeMerchantService` stands a dye merchant at a town's dye works, and one in every capital, when a world scene is cut.

## Removing it

Delete `Assets/FishMMO/Modules/Dyeing` and `Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/DyeMerchant` (to check it,
follow [the gate](../../README.md#removing-a-module-the-gate)). Items that are dyed keep their dye. No table belongs to the module.

## License

This project is subject to the FishMMO project license.
