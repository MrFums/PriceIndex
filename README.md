# Price Index

See what your loot is worth without leaving the game. Inspect an item and two rows are added under its stats:

- **Flea Market**: what it sells for on the flea
- **Best trader**: the trader who pays the most, and how much

![Gun and gear prices](imageExamples/character-gun.gif)

Hover a row for the details. The same prices show under the item's name when you hover it, and every item in your stash and inventory gets a small price tag.

![Helmet prices](imageExamples/helmet.gif)

Prices count what's actually on the item: a gun's parts, armour plates, rounds in a magazine, and the condition of every part. What's packed inside a rig, bag or case isn't counted.

If you can't list an item on the flea yet (flea level, found in raid only, or Better Flea's bans and unlock levels), its flea price still shows, marked locked and orange on the tag, so you know only a trader will buy it for now.

## Made for Better Flea
Price Index is made to be used with [Better Flea](https://github.com/MrFums/BetterFlea), but works fine without it.

- **With Better Flea 2.3.0 or newer** on the server, the flea price is Better Flea's own price for that exact item, with its price multiplier, marked key multiplier and Wipe Cycle applied. With **2.5.0 or newer**, your whole stash is priced in a handful of requests when you reach the menu.
- **Without it**, or with an older Better Flea, the flea price is worked out from the base game's flea prices, one request per kind of item. It asks for what's on screen and remembers the prices for 4 hours, also after a restart. You can change that in F12.

The flea row's tooltip says which one you're looking at.

## Install
There's a zip for SPT 5.0 and one for SPT 4.1, so grab the one for your version. Client only, nothing goes on the server. Extract the zip into your SPT folder. It puts the plugin in `BepInEx\plugins\PriceIndex`. Not needed on a headless client.

Works with Fika on SPT 4.1. On SPT 5.0 I've only tried the menus with Fika installed, not a Fika raid.

To remove it, delete that folder.

## Settings
Press **F12** in game > Fums-PriceIndex.

- **Inspect window**: where the prices go in the inspect window, or off.
- **Hover tooltip**: prices under the item's name when you hover it. The tooltip opens straight away instead of after the game's short delay.
- **Price on items**: a price tag on your items. Flea, best trader, or whichever pays the most (the default).
- **Price position on items**: bottom left, stepped up past the game's own icons, or halfway up the left edge.
- **Stacks**: price one item, the whole stack, or both.
- **Shows in**: the inspect window, hover tooltip and price on items each have their own. Tick Stash, Raid, or both.
- **Price tag style**: a small price tag (the default), or a plain dark tab with bigger text, the same look as [Stat Index](https://github.com/MrFums/StatIndex).
- **Price tag size on items**: make the price tag bigger or smaller.
- **Show ₽ on tags** (off by default): rouble prices on items get the sign, `12k ₽`.
- **Exact prices on tags** (off by default): the full price on items, `12 345`, instead of `12k`.
- **Price per slot on tags** (off by default): the price on items is per slot they take up, so a 20k item that takes 4 slots shows `5k`.
- **Show in weapon modding** (on by default): untick to hide the price tags and colours on parts in the modding and weapon build screens.
- **Show on trader stock** (on by default): untick to hide the price tags and colours on what traders sell, which also makes opening a trader lighter. Your own items keep theirs.
- **Toggle price tags**: a key to hide the prices on items and bring them back. No key is set by default.
- **Display currency**: show every price in roubles (the default), dollars or euros, at the traders' exchange rate. Colours still go by roubles.
- **Include Fence**, and how often flea prices are asked for again.

### Colours
Colour items by how much they're worth. Off by default: tick **Colours** to turn it on.

- **Tiers**: 5 tiers, each with a minimum price and a colour. Click the colour for sliders, or type a hex code. The defaults run grey, green, blue, purple and gold, from 0 up to 250k. Tiers 6, 7 and 8 are there too, off until you tick them.
- **Colour categories**: tick which kinds of item get colours. Untick Keys to keep another mod's key colours, such as Better Keys.
- **Colour by price per slot** (off by default): the tier is picked from the price per slot the item takes up.
- **Colours based on**: the flea price, the best trader's, or whichever pays more.
- **Colour item backgrounds** (on by default), with a strength slider.
- **Colour item names**: on the item, in the hover tooltip, or both (the default).
- **Colour prices**: the price text, a coloured background on the price tag, or both.
- **Unsellable colour**: items that can't be sold. Things no trader buys and the flea won't take, like secure containers, get no price at all.
- **Highlight flea-banned items** (on by default): items the flea has banned get their own background colour, red by default. On whenever Colours is on, and can be turned off on its own. With Colour item names on, the name uses this colour too.
- **Colour stacks by type**, **Colour mags as fully loaded**, **Colour money as full stack** and **Colour banned ammo by flea price** keep colours steady as things get used up. Ammo is coloured by what 100 rounds are worth, so it spreads across the tiers.

## Other mods
- **Choo² Trader Modding**: its price tags sit on the same items. Turn off its "Show price tags on items" and "Show flea price tags", or untick Price Index's **Show in weapon modding**.
- **Show Me The Money**: both add prices to the hover tooltip, so you'll see two sets. Turn off its trader and flea prices, or Price Index's **Hover tooltip**. Its quicksell part works fine alongside.
- **Other mods that show prices on items or in tooltips** will do the same. Turn off the same feature in one of the 2 mods.

## Building
Put your SPT 5.0 folder in `spt-path.txt` and your SPT 4.1 folder in `spt41-path.txt`, then run `build.ps1`. It builds both, zips them into `dist\5.0` and `dist\4.1` and installs each one. Add `-Spt 5.0` or `-Spt 4.1` for just one, and `-NoInstall` to leave your game folders alone.

## Reporting issues
Please report issues in my Discord thread on the SPT server [here](https://discord.com/channels/875684761291599922/1562201063535415536), in this mods issue section, or on [GitHub issues](https://github.com/MrFums/PriceIndex/issues).

**Disclaimer:** Price Index was made with help from Claude, an AI model by Anthropic. Claude helped with the code, the code review, and the docs.
