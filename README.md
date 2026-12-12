<h3 align="center">ExcelShopSync</h3>

<div align="center">
    <a href="./LICENSE"><img src="https://img.shields.io/github/license/FreidFry/ExcelShopSync?label=License&color=brightgreen&cacheSeconds=3600" alt="License"/></a>
    <a href="http://github.com/FreidFry/ExcelShopSync/releases/latest"><img src="https://img.shields.io/github/v/release/FreidFry/ExcelShopSync?style=square&color=brightgreen&cacheSeconds=3600" alt="Release"/></a>
</div>

#### Other languages
- [Українська](README_ua.md)
- [Русский](README_ru.md)

This program is designed to simplify and partially automate the process of updating price lists and product availability on marketplaces and in online stores. It helps to quickly and efficiently synchronize data between different sources, minimizing manual labor and reducing the likelihood of human errors.

### The provided functionality allows:
- Transferring by article numbers:
    - Product prices
    - Product availability and quantity
    - Discounts (with dates and without)
    - Product statuses (e.g., "Ready to ship")
- Increasing prices by a certain percentage.
- Specifying links for different article numbers to a product.
- Working with multiple files simultaneously.

---

## Program Usage Instructions

The program is intended for processing data from Excel files — synchronizing prices, availability, discounts, and other parameters between price lists and marketplaces.

⚠️ **Important:** The program works **by article numbers**, exact match is mandatory unless a link is specified. Even a difference in one character (e.g., `K` and `К`) is critical.

---

## Preface:
- It is recommended to create backup copies of files before processing.
- The program does not support macros and complex formulas in Excel files.
- Processing large files may take some time, please be patient.
- The program is not intended for processing password-protected files.
- If you encounter problems or have questions, please contact the details at the end of the instructions.

### Recommendations before starting

- Follow the instructions below.
- All Excel files must be **closed** before starting processing.
- Use files in the formats: `.xlsx`, `.xlsm`.
- If errors occur, check the correctness of the headers and the presence of all necessary columns.

---

#### Description of subsequent terms:
- **Target** — the file(s) where changes will be made.
- **Source** — the file(s) from which data for changes will be taken.
- **Article Number** — a unique product identifier used for matching between Target and Source.
- **Price List** — the Source file containing current product prices.

- **Required fields** — columns that must be present in the files for the program to work correctly.
- **Additional fields** — columns that can be used for extended functionality but are not mandatory.

---

## Usage

<details>
<summary>Main Window</summary>

### 1. Loading Target Files
- Card **Files to update**, button **Add files**
- Used for making changes.

### 2. Loading Source Files
- Card **Data sources**, button **Add files**
- Used as data sources.

> **Recommendation:** use a minimal number of Source files with duplicate article numbers to avoid conflicts.
> - **Reason:** if the same article number appears in several Source files, the value from the first found product with this article number will be used; if the prices differ, the program asks which one to take. Values that were not used are listed on the "Skipped" tab of the preview.

> **Tip:** if you have several price lists **WITH THE SAME PRODUCTS**, merge them into one file before processing to get the expected result.
> - If you have no matching article numbers between files, then you can use multiple Source files.

---

### Price lists without standard headers
If a price list has no headers, or its columns shift down the sheet, mark it yourself: select the files, open **File details** → **Data**.
1. Click the first article cell, then its price cell (a merged cell may be clicked anywhere). Quantity and availability work the same way.
2. If the columns change further down, click the first article in the new place: a new block starts from that row. An article on the same row adds one more product.
3. **Find automatically** looks up articles known from the files to update. **Stop reading here** skips the rows below.

The marks are saved and applied to the next price list with the same structure. If its rows have moved and the new place is unclear, the run does not continue until you check the marks. At launch the program also offers to edit the columns of unmarked price lists.

## Operation Selection

### Price Transfer
- **Checkbox:** `Copy prices`
#### Required Fields:
- `Article`, `Price`

> **Mandatory:** if you are transferring values from a price list, the values must be **under the corresponding columns**.

---
### Availability Transfer
- **Checkbox:** `Copy availability`
#### Required Fields:
- `Availability`

---

### Quantity Transfer
- **Checkbox:** `Copy quantity`
#### Required Fields:
- `Quantity`

---

### Price Increase
- **Checkbox:** `Markup`
- Specify the markup percentage: any non-negative number (above `200` the program asks for confirmation).

> **Where it goes:** the new price is written to the `Old price` column, and `Price` stays the same. If the shop template or the file has no `Old price`, `Price` itself is changed.

> **Details:** Treated as a percentage. 1 == 101%, 2 == 102%, 99 == 199%, 100 == 100%, 101 == 101%... 200 == 200%, 201 == 201%...  
> entering `0` or `100` - the price will not change.

> **Hint:** if you want to increase the price by 10%, enter `10` or `110`. But if you enter more than 200, you will be asked for confirmation.

---

### Discount Transfer
- **Checkbox:** `Copy discount`
#### Required Fields:
- `Discount` (only from store to store)

> **Important:** the transfer of discount percentages works in such a way that it **does not convert 110% to 10%**, but simply **copies the value from one column to another.** Be careful when using. `15`, `15%` and the Excel percent format mean the same. A discount whose end date has passed is not copied.

---

### Discount Date Transfer
- **Checkbox:** `Copy discount dates`
#### Additional Fields:
- `discount from/to` (only from store to store)

> **Mandatory:** `Date Format` must be filled in in the shop template, otherwise dates are not copied. The `Build…` button next to it works the format out from a date in the shop file.  
> `Discount End Date` and `Discount Start Date` are used only if they are present in the store.  
> There is actually no such field as "Discount Date". The date is taken from a column in one store and transferred to a column in another store if it is present.

---

### Finding Missing Article Numbers
- **Checkbox:** `Find missing products`
- Allows finding article numbers that are in the Target files but are missing in the Source files.
- Missing articles and rows with an empty article are listed in the preview before saving and in the run report (an `.xlsx` next to the saved file).
- The article cells of missing products are highlighted in the target file.
- Requires at least one source file.

---

### Marking Missing Products as Out of Stock
- **Checkbox:** `Also mark them out of stock` — a sub-option of `Find missing products` (expand it with the arrow on the task row); it runs only while that task is checked.
- Products of the Target file whose article is not in any Source file get "out of stock" availability and quantity `0`.
- Only the columns that the shop has are changed (`Availability` and/or `Quantity`).
- The "out of stock" value is taken from the shop's availability map; if it is not set, only the quantity is zeroed and a warning is shown.
- Requires at least one source file, and products must be read from every source file; otherwise nothing is changed.
- Runs after the availability and quantity transfer.

---

### Launch
- Button: **Execute**
1. Make sure files are loaded
2. Set parameters
3. Click "Execute" and check the changes in the preview
4. Wait for the `Finished` message. Files in which nothing changed are not saved

---

## Mandatory Conditions

- Column names must be correct (If it's a price list):
    - **Article Number:** `Article`, `Артикул`, `Артикул товара`, `Артикул товару`
    - **Price:** `Price`, `Цена`, `Ціна`
    - **Availability:** `Availability`, `Наличие`, `Наявність`
    - **Quantity:** `Quantity`, `Количество`, `Кількість`, `Остаток`, `Залишок`

❗Letter case, extra spaces, a trailing colon and units (`Price, UAH`) don't matter. Other words in a header do.

> A row without an article is not a product. If a task transferred nothing, the reason is shown on the `Errors` tab of the preview. Odd values (price 0, discount over 100%, a similar article in the source or in the links database, formulas to be recalculated in Excel) are listed on the `Attention` tab.

</details>

<details>
<summary> Shop templates </summary>

### Opening the shop templates
- `Settings` -> `Shop templates` -> `Open`

### Window Description
- **Left:** list of stores with the ability to select for editing. (Unnecessary stores can be deleted)
- **Button bottom-left:** Allows adding stores.
- **Top right:** the columns found in the loaded file. Remove the extra ones with the cross.
- **Below:** Fields for column names corresponding to various parameters (values are taken from the columns found).

> **How the shop is recognized:** by the "Columns found" list. A file matches if it has more than half of these columns, or at least three that never occur in an ordinary price list.
> Columns that depend on the product category (e.g., `color`, `size`, `material`, `material|45234`, etc.) are better removed from the list: they get in the way of recognition. If several shops match, the program asks you to choose.

### Purpose
- Allows saving column settings for various stores.
- You can add, delete, and edit stores.

> **Please note:** Changes take effect as soon as you save them.

### Adding a Store
- Button: `New shop`
- Enter the store name.
- Click the `Load headers from file…` button
- Specify the column names for the article number, price, availability, and other parameters present in the store.

</details>

<details>
<summary>Product Link Table</summary>

### Opening the Product Link Table
- `Product links`

### Window Description
- **Button: `Add New Product`**
- **Button: `Import from old database`** - adds links from a `Products.db` file of a previous version (your own old database is transferred automatically at the first start)
- Table with columns:
> **Master** - the main product article number to which other article numbers will be linked. **(article number from the price list)**  
> **Linked Article** - the article number that will be linked to the main one. **(article number from the store)** The column name is the store where this article number is used.

> **Attention:** if you have multiple stores, then for each store there should be its own column with the store name.  
> If your article number in the store matches the article number in the price list - you do not need to add a link.
> If your article number in a specific store matches the article number in the price list - add links only for those stores where the article number differs. (but you can add for all stores if you wish)

</details>

---

## Examples

### Example 1

✅ Correct View:

| Article | Price | Article | Price |
 |---------|-------|------------------|----------------|
| A001    | 100   | A001-C           | 80             |

❌ Error:

| Артикул | Article | Цена |
 |---------|---------|------|
| A001    |         | 100  |

> In this case, only the `Article` column will be processed. And since it has no value
>     - the product will not be found and processed.

### Example 2

✅ Correct View:

| Article  | Price    | Availability | any | any   | any |
 |----------|----------|--------------|-----|-------|-----|
| Product1 | 200      | InStock      | ... | ...   | ... |
| any      | Article  | Availability | any | Price | any |
| ...      | product2 | InStock      | ... | 300   | ... |
| ...      | product3 | InStock      | ... | 700   | ... |

❌ Error:

| Article  | Price    | Availability | any | any   | any |
 |----------|----------|--------------|-----|-------|-----|
| Product1 | 200      | InStock      | ... | ...   | ... |
| any      | Article  | Availability | any | Price | any |
| ...      | product2 | InStock      | ... | 300   | ... |
| product3 | 700      | InStock      | ... | ...   | ... |

> The output will be -> Product1 with price 200 in stock, Product2 with price 300 in stock, Product3 - ignored

### More details in the instruction located in the application.
`More` -> `Instruction`

---

## Reiteration of Important Points

<details>
<summary>General</summary>

> - Double-check the results after processing.

> - Follow the instructions below.

> - All Excel files must be **closed** before starting processing.

> - Use files in the formats: `.xlsx`, `.xlsm`.

> - If errors occur, check the correctness of the headers and the presence of all necessary columns.

> - The program works **by article numbers**, exact match is mandatory unless a link is specified. Even a difference in one character (e.g., `K` and `К`) is critical.

> - It is recommended to create backup copies of files before processing.

> - The program does not support macros and complex formulas in Excel files.

> - Processing large files may take some time, please be patient.

</details>

<details>
<summary> Operations </summary>

> **Recommendation:** use a minimal number of Source files with duplicate article numbers to avoid conflicts.
> - **Reason:** if the same article number appears in several Source files, the value from the first found product with this article number will be used; if the prices differ, the program asks which one to take. Values that were not used are listed on the "Skipped" tab of the preview.

> **Tip:** if you have several price lists **WITH THE SAME PRODUCTS**, merge them into one file before processing to get the expected result.
> - If you have no matching article numbers between files, then you can use multiple Source files.

> **Mandatory:** if you are transferring values from a price list, the values must be **under the corresponding columns**. (relevant for price lists, stores usually adhere to the standard anyway)

### Price Increase
> **Details:** Treated as a percentage. 1 == 101%, 2 == 102%, 99 == 199%, 100 == 100%, 101 == 101%... 200 == 200%, 201 == 201%...  
> entering `0` or `100` - the price will not change.

> **Hint:** if you want to increase the price by 10%, enter `10` or `110`. But if you enter more than 200, you will be asked for confirmation.

### Discount Transfer

> **Important:** the transfer of discount percentages works in such a way that it **does not convert 110% to 10%**, but simply **copies the value from one column to another.** Be careful when using. `15`, `15%` and the Excel percent format mean the same. A discount whose end date has passed is not copied.

### Discount Date Transfer
> **Mandatory:** `Date Format` must be filled in in the shop template, otherwise dates are not copied. The `Build…` button next to it works the format out from a date in the shop file.  
> `Discount End Date` and `Discount Start Date` are used only if they are present in the store.  
> There is actually no such field as "Discount Date". The date is taken from a column in one store and transferred to a column in another store if it is present.

</details>

<details>
<summary>Shop templates</summary>

> **How the shop is recognized:** by the "Columns found" list. A file matches if it has more than half of these columns, or at least three that never occur in an ordinary price list.
> Columns that depend on the product category (e.g., `color`, `size`, `material`, `material|45234`, etc.) are better removed from the list: they get in the way of recognition. If several shops match, the program asks you to choose.

</details>

<details>
<summary>Product Link Table</summary>

> **Attention:** if you have multiple stores, then for each store there should be its own column with the store name.  
> If your article number in the store matches the article number in the price list - you do not need to add a link.
> If your article number in a specific store matches the article number in the price list - add links only for those stores where the article number differs. (but you can add for all stores if you wish)

</details>

---

## Contacts

Questions/Suggestions?  
Write to:  
[Telegram](https://t.me/Freid4)  
[Email](mailto:f4labs.study@gmail.com)

---

# Disclaimer:
Use of this program is at your own risk. The author is not responsible for any losses or damages arising from the use of the program. Any errors or problems encountered during the use of the program cannot be presented to the author as claims or demands for compensation. Furthermore, the author does not guarantee that the program will work without failures or errors and is not responsible for any consequences arising from the use of the program. Errors in the program may be fixed in future versions, but the author is not obligated to provide support or updates for the program. Users must independently assess the risks and take precautions when using the program. Any errors related to incorrect results are the result of your inattention and cannot be used against the author.