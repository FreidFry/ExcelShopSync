<h3 align="center">ExcelShopSync</h3>

<div align="center">
    <a href="./LICENSE"><img src="https://img.shields.io/github/license/FreidFry/ExcelShopSync?label=License&color=brightgreen&cacheSeconds=3600" alt="License"/></a>
    <a href="http://github.com/FreidFry/ExcelShopSync/releases/latest"><img src="https://img.shields.io/github/v/release/FreidFry/ExcelShopSync?style=square&color=brightgreen&cacheSeconds=3600" alt="Release"/></a>
</div>

[Українська](README_ua.md) · [Русский](README_ru.md)

A Windows and Linux program that updates your shop's or marketplace's Excel files from supplier price lists. Products are matched by article number, and files are saved only after you have reviewed the changes.

<p align="center"><img src="Ui/Web/img/main.png" alt="Main window of the program" width="720"/></p>

## What it does

- Copies prices, availability, quantity, discounts and discount dates.
- Adds a percentage markup and rounds prices.
- Finds products the supplier no longer has and marks them as out of stock.
- Reads price lists without headers: you can mark the columns by clicking them.
- Links products that have different articles in different shops.
- Updates several files at once and saves a report of all changes.

Files are processed on your computer and are not sent anywhere. The program goes online only to check for updates.

## Installation

**Windows:** download `ExShSy-…-win-x64-setup.exe` from the [latest release](https://github.com/FreidFry/ExcelShopSync/releases/latest) and run it. Administrator rights are not needed. The installer is not signed, so Windows may warn about an unknown publisher: click **More info → Run anyway**. Uninstalling the program keeps your templates, settings and product links.

**Without installing, or on Linux:**

1. Download the archive from the same release: `ExShSy-…-win-x64.zip` for Windows or `ExShSy-…-linux-x64.tar.gz` for Linux.
2. Unpack it into a separate folder.
3. Run `ExcelShopSyncronizer.exe` (`ExcelShopSyncronizer` on Linux).

You don't need to install .NET or Excel. The program will tell you about new versions.

## Quick start

1. Describe your shop: **Settings → Shop templates → Open**. Load the headers from the shop's file and tell the program where the article, price and availability are. You only do this once.
2. Close the files in Excel and back them up.
3. Add the shop's file to **Files to update** and the price list to **Data sources**.
4. Tick what you need under **What to do** and click **Execute**.
5. Review the changes and click **Save**. By default the result goes to a new file and the original stays as it was.

## Good to know

- Articles must match **character for character**: Cyrillic `К` and Latin `K` are different letters. If the articles differ, add a link in the **Product links** window.
- `.xlsx` and `.xlsm` files without a password are supported. Formulas are not recalculated and macros are not run.
- A price list needs the headers `Article`, `Price`, `Availability`, `Quantity`. If it has none, mark the columns yourself.

## Guide

The full guide, with screenshots and price list rules, opens in the program: **Help → Instruction**.

---

## Contacts

Questions/Suggestions?  
Write to:  
[Telegram](https://t.me/Freid4)  
[Email](mailto:f4labs.study@gmail.com)

---

# Disclaimer:
**The program is provided "as is", without warranty of any kind, and you use it entirely at your own risk.**

1. **No warranty.** The author does not guarantee that the program works without errors or interruptions, that its results are correct and complete, or that it suits your purposes.
2. **You check the result.** The program changes prices, stock, availability and discounts automatically and may make mistakes. Before uploading files to a shop or marketplace, check them and keep backups. The decision to use the result is yours alone.
3. **No liability.** To the maximum extent permitted by law, the author is not liable for any direct, indirect, incidental or other damages related to the program or the inability to use it, even if warned that they were possible. This includes:
   - wrong prices, discounts, stock or availability, and sales or cancelled orders caused by them;
   - fines, restrictions and blocks imposed by marketplaces, and claims by customers or other third parties;
   - lost profit, downtime, and lost or damaged files and data.
4. **No claims.** To the same extent, claims for compensation, refunds or correction of consequences are not accepted.
5. **No obligations.** The author is not obliged to provide support, fix errors or release updates. Help and fixes are voluntary and create no obligations. Donations are voluntary too: they are not payment for the program or for support.
6. **Trademarks.** The program is independent and is not affiliated with or endorsed by Microsoft or any marketplace. Excel and other names belong to their owners.

The program is distributed under [GPL-3.0](./LICENSE). This section explains sections 15–17 of the license and does not limit the rights it grants; if they differ, the license prevails.

If these terms do not suit you, do not use the program.
