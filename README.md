# Global Goods Analytics

See which goods are in short supply across the world in **High Seas, High Profits!** Open **Analytics → Goods** to compare monthly production, consumption and net balance for all 21 goods.

**[Download GlobalGoodsAnalytics.dll](https://github.com/lachlanfairbank/global-goods-analytics/releases/latest/download/GlobalGoodsAnalytics.dll)**

## Install

Close the game. In your Steam library, right-click **High Seas, High Profits!** and choose **Manage → Browse local files**. Keep that folder open.

If MelonLoader already works in your game, skip to [Add the mod](#add-the-mod).

### Windows

1. Download [MelonLoader.Installer.exe](https://github.com/LavaGang/MelonLoader.Installer/releases/latest/download/MelonLoader.Installer.exe) and run it.
2. Select **High Seas, High Profits!**. If it isn't listed, browse to `trading-game.exe` in the game folder.
3. Click **Install**, then follow the steps below to add the mod.

### Linux (native Steam version)

1. Download [MelonLoader.Installer.Linux](https://github.com/LavaGang/MelonLoader.Installer/releases/latest/download/MelonLoader.Installer.Linux). In its file properties, allow it to run as a program, then open it.
2. Select `high-seas.x86_64` in the game folder and click **Install**.
3. In Steam, open the game's **Properties → General → Launch Options**. If the field is empty, paste the line below. If you already have launch options, put `LD_PRELOAD=./MelonLoader.Bootstrap.so` before `%command%` and keep your other options.

```sh
LD_PRELOAD=./MelonLoader.Bootstrap.so %command%
```

### Add the mod

1. Download [GlobalGoodsAnalytics.dll](https://github.com/lachlanfairbank/global-goods-analytics/releases/latest/download/GlobalGoodsAnalytics.dll). Both systems use the same file.
2. Put the DLL in the game's `Mods` folder. If the folder is missing, create it beside the game executable.
3. Start the game, load a save and open **Analytics → Goods**.

## Read the table

- **All** lists every good, starting with the largest shortage.
- **Deficit** shows goods whose consumption exceeds production. The balance is red.
- **Surplus** shows goods whose production exceeds consumption. The balance is green.

The table includes towns, your businesses and AI traders. It updates every eight turns and keeps your selected filter. The balance is production minus consumption. Trades and missing supplies can change how much stock actually accumulates.

To update, close the game and replace the DLL. To uninstall, delete `GlobalGoodsAnalytics.dll` from `Mods`.

Tested on native Linux. Windows uses the same mod file but hasn't been tested yet.
