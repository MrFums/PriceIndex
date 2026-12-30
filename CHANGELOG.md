# Changelog

## 1.5.0

One version number for SPT 4.1 and 5.0 from now on. They're still separate zips.

**Both versions**

- **Price per slot on tags** in F12 (off by default). The price on an item is what it's worth per slot, so something worth 20k that takes 4 slots shows 5k. The tooltip and inspect window still have the full price. Thanks to freestyle for the idea.
- **Price tag style** in F12. Pick **Tab** if you want the prices to look like Stat Index's stats: a plain dark tab with bigger text. The price tag is still the default.
- **Show on trader stock** in F12 (on by default). Untick it if opening a trader stutters: no price tags or colours on what the trader sells, and nothing gets priced until you hover it. Your own items keep theirs. Thanks to ihatepepl for the idea.
- **Colour by price per slot** changes the colour when you fold a gun's stock.
- Item names go back to the game's own colour when you turn colours off, or only colour the backgrounds. They went white.
- With Better Flea, an item it has no price for could stop the others around it from getting theirs for a bit, and never got its own average price.
- You can set a key to hide the prices on items and bring them back: **Toggle price tags** in F12. There's no key set by default.
- **Show in weapon modding** in F12 (on by default). Untick it to get the price tags and colours off the parts when you're modding, handy if another mod puts its own info there.
- Items you can't sell anywhere, like secure containers, don't show a price anymore. If the flea won't take it and no trader buys it, there's no price on the item, in the hover tooltip or in the inspect window. Your Kappa isn't 4.9M anymore.
- No more red `[UNHANDLED][/betterflea/item-price]` line in the server log when you don't have Better Flea. It never broke anything, it just looked bad.
- A lot fewer price requests in the server log if you don't use Better Flea. It only asks for items you're actually looking at, and it remembers the prices for 4 hours, even if you restart the game. It used to ask for your whole stash on every start, and again every half hour. You can change how long in F12, **Flea price refresh without Better Flea (minutes)**. Thanks to davefarra221 for pointing it out.
- Visiting a trader in person doesn't make Price Index think you're in a raid anymore. If you had prices or colours set to show only in the stash, they were gone after a visit until your next raid or a restart.

**4.1 only**

- **Display currency**, **Show ₽ on tags** and **Exact prices on tags**, same as in 1.4.0 for SPT 5.0 below. Thanks to mattpsvreis for the display currency idea (PR #5).
- Colour settings are hex codes in the config file, such as `#4DA3FF`. Colours you've already picked still load.

## 1.4.0 for SPT 5.0

- New **Display currency** in F12: Roubles (the default), Dollars or Euros. Every price Price Index shows uses it: flea and trader prices, prices on items, the hover tooltip, the inspect window, the worth of money stacks and the "gets you more" lines. Dollars and euros use the traders' exchange rate, the same one the server and the flea value money at. A trader who pays in that currency, such as Peacekeeper with Dollars, shows exactly what they pay. Colours still use the price in roubles, so changing the currency never changes an item's colour. Prices show in roubles until a trader's prices have loaded. Thanks to mattpsvreis for the idea (PR #5).
- Dollar and euro prices on items show their sign in front, with whole numbers below 1,000: `$98`, `$1.2k`, `$16k`, `€92`. Anything under 1 shows as `<$1` or `<€1`.
- New **Show ₽ on tags** (off by default): rouble prices on items get the sign after the number, `12k ₽`, like the game and the tooltip.
- New **Exact prices on tags** (off by default): prices on items show the full number, `12 345`, `$1 234` or `12 345 ₽`, instead of `12k`. A price too long for a small item gets smaller text so it still fits.
- No more "Could not put a price on an item" errors, with an OverflowException, on items the game can't price for a trader, such as a very big stack or a packed container. That trader is skipped for that item and the rest still show.
- Built for SPT 5.0: everything in 1.3.1 for SPT 4.1, plus the above.
- Colour settings are hex codes in the config file, such as `#4DA3FF`. Colours saved by the 4.1 version still load.
- An item you're searching or examining gets its price within a quarter of a second of being revealed.

## 1.3.1

- Scrolling the stash is smoother. Each item's price is worked out once and kept until its price, its condition or your traders change.
- Your stash is priced in the background once its prices arrive, so the first scroll through it is smooth too.
- Prices that are due a refresh keep showing while the new price loads.

## 1.3.0

- New **Presets** at the top of F12: one click sets up the Display and Colours settings. Minimal: prices in the hover tooltip only. Default: the settings Price Index comes with. Colours: the default prices, with items, names and price tags coloured from cheapest to dearest. Colours, no tags: items and names coloured, with no price on items. Both colour presets colour every item by the price it shows, not by a full stack or a full mag. Each one puts the Display and Colours settings back to their defaults first, apart from Colour categories, so tweak from there.
- Trader prices show again after a raid. They stayed at "..." in the stash until you sold something to a trader, because the trader price lists weren't asked for again.
- Coloured item backgrounds no longer hide the game's own highlights. Hovering an item lights it up again, and dragging an item shows the soft yellow highlight on the containers and stacks it can go into. Red backgrounds for guns missing parts and the repair buff's gold show through too.
- New **Colours show in** in F12: where backgrounds and names on items are coloured, Stash, Raid or both. It no longer follows **Price on items shows in**, so you can keep the colours in a raid with no price tags.
- New **Flea prices** (on by default): untick to hide the flea market everywhere. The hover tooltip and inspect window show only the trader line, prices on items show the trader's price, colours use the trader's price and there's no flea-banned highlight. No flea prices are asked for. The flea is hidden the same way when the server has the flea market turned off.
- New **Price per slot** (off by default): items bigger than one slot also show what they're worth per slot in the hover tooltip and inspect window, so a 4-slot item worth 20,000 shows 5,000/slot after its price.

## 1.2.4

- New **Colour categories** in F12: tick which kinds of item get colours (Weapons, Weapon parts, Ammo, Gear, Containers, Keys, Meds, Food, Barter, Info, Money, Other). All are ticked by default. Untick one, such as Keys or Ammo, and those items get no background, name colour, price colour or flea-banned highlight.
- Stacks in containers, such as ammo in a loot crate or a body, are priced for the whole stack again instead of one item. Only a trader's stock and flea offers show the price of one item.
- Keychains from Gilded Key Storage count as Keys instead of Weapon parts, so unticking Keys in **Colour categories** leaves keys and keychains uncoloured, for anyone using colour-coded keys from another mod. Any weapon part whose slots only take keys counts as a key.

## 1.2.3

- Without Better Flea, flea prices are the flea market's own averages again, asked for per item. They were coming from a trader price list that sits well below the flea (a Bundle of wires showed 7,400 instead of about 31,000). Each item's average is kept for 30 minutes, so the server isn't asked again and again.
- Without Better Flea, a gun is priced the way the server prices it when you list it: the flea average for that gun, by its condition. Its attachments are no longer added on top, which counted them twice (an SVD showed about 820k instead of about 410k).
- That trader price list is no longer used anywhere. With Better Flea, a price shows once Better Flea answers, with no early guess. If Better Flea has no price for an item, the flea market's own average is used instead.
- Without Better Flea, your stash and gear are priced as soon as you reach the menu, and flea averages are saved to `BepInEx\cache`, so the next time you play they show straight away while fresh ones load.

## 1.2.2

- A gun with banned ammo loaded, or armour with a banned plate, keeps its flea price and colour instead of falling back to the trader's price. The flea tooltip says to take the banned parts off before listing it.
- New **Colour by price per slot** (off by default): the tier is picked from what the item is worth per slot it takes up, so an item worth 20k that takes 2 slots is coloured as 10k. The price on the item still shows the full price.
- New **Tier 6**, **Tier 7** and **Tier 8**, off by default. Tick one for an extra tier above the others. The defaults are orange from 500k, pink from 1M and cyan from 2M.

## 1.2.1

- New **Highlight flea-banned items** (on by default) and **Flea-banned colour** (red): items the flea has banned get a background of their own colour, instead of a colour from the trader's price. It comes on with Colours, and can be turned off on its own. Only real bans count, not items locked by flea level or found in raid. With Better Flea, its ban list is used; without it, the game's own bans.
- With **Colour item names** on, a flea-banned item's name uses the flea-banned colour too, on the item and in the tooltip.
- Banned ammo keeps its tier colour while **Colour banned ammo by flea price** is on.
- New default **Unsellable colour**: #b48787. Your saved settings aren't changed.

## 1.2.0

### Colours
- New **4. Colours** section in F12: colour items by how much they're worth, with 5 price tiers. Each tier has its own minimum price and a colour picker (click the swatch for sliders, or type a hex code). The defaults run grey, green, blue, purple and gold, from 0 up to 250k.
- Colours are off until you tick **Colours**. Then item backgrounds are coloured, with a strength slider.
- **Colour item names**: on the item, in the hover tooltip, or both.
- **Colour prices**: the price text, a coloured background on the price tag, or both.
- **Colours based on**: the flea price, the best trader's, or whichever pays more.
- Items that can't be sold show in red (**Unsellable colour**).
- Colours stay put as things get used up, each with its own switch: ammo is coloured by what 100 rounds are worth, mags as if fully loaded, money by a full stack, and banned ammo by its flea price so it still ranks by how good it is.
- Roubles, dollars and euros are coloured too. Hover them to see what the stack is worth in roubles.

### Prices
- Prices are ready before you open the stash. Your stash and gear are priced as soon as you reach the menu, and again after each raid, so colours and prices never pop in.
- With Better Flea 2.5.0 or newer, the whole stash is priced in a handful of requests. Items that turn up later are asked for together.
- Without Better Flea, flea prices come from the price list the game already downloads, so they're instant and send no requests.
- **Price on items** set to Most skips a flea price you can't get yet and shows the trader's price, unless no trader buys it.
- New **Price tag size on items** slider.

### Fixes
- Price requests are limited to 20 a second, with hover and inspect first, so a big stash no longer floods the server. This fixes the SSL errors some players saw.
- After 3 failed price requests in a row, requests pause for 10 seconds, then longer up to a minute, so a struggling connection isn't flooded.
- A failed price request is tried again after 10 seconds.
- When a price changes, every item of that kind updates together.
- Redrawing prices is spread over a few frames, so moving, looting or unloading items doesn't stutter.

## 1.1.0

- The hover tooltip opens straight away instead of after the game's 0.6 second delay.
- Prices start loading as soon as an item shows in a grid, even with price tags off, so they're ready by the time you hover or inspect it. The item you hover or inspect is asked for ahead of the rest.
- New: **Inspect window shows in**, **Hover tooltip shows in** and **Price on items shows in**. Tick Stash, Raid or both for each one. Tick neither to turn it off.
- Removed: **Show in raid** and the **Hover tooltip** on/off switch. The settings above replace them.

## 1.0.0

First release. Made to be used with Better Flea, but works fine without it.

- Inspect an item and two rows are added under its stats: the Flea Market price and the trader who pays the most. Hover a row for the details. They can go in with the item's stats or on a line of their own, above or below.
- The same prices show under the item's name when you hover it.
- A price tag on every item in your stash and inventory: the flea price, the best trader's, or whichever pays the most (the default). It sits bottom left on a small tag, stepped up past the game's own icons (a part's type icon, a mag's icon, a gun's calibre). Prices read `<1k`, `8.5k`, `37k`, `1.2M`.
- Prices count what's actually on the item: a gun's parts, armour plates, rounds in a magazine, and the condition of every part (durability, key uses, med and fuel left). What's packed inside a rig, bag or case isn't counted.
- Items in a body's or container's pockets get their tag only once they've been searched.
- With Better Flea 2.3.0 or newer on the server, the flea price is Better Flea's own price for that exact item, the same one it judges your listing against. Without it, the flea price is worked out from the base game's flea prices, a gun from its parts. The flea row's tooltip says which one you're looking at.
- The best trader is priced the way their sell screen prices it (attachments, condition, your loyalty level). Dollars and euros are converted to compare. Traders you haven't unlocked are skipped, and Fence can be left out.
- The flea price still shows when you can't list an item there yet. The row reads **Flea market (locked)** and its tooltip gives the reason: flea level, found in raid only, or with Better Flea its bans, item unlock levels and trader-bought items. Until then, only traders will buy it. On the price tag a locked flea price is orange.
- A trader's stock, and lots bigger than a stack can be (a trader's 99999 on the flea), show the price of one item everywhere: the tag, the tooltip and the inspect window.
- Flea prices are kept for two minutes, then asked for again, and everything showing one updates when the new price comes in.
- Price tags cost almost nothing per frame: each one is placed when its item shows, then left alone.
