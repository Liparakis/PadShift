# Translating PadShift

Every text in PadShift comes from [english.json](../PadShift.Core/assets/languages/english.json). A translation is a copy of that file in another language. You need a text editor and no programming.

## Try it

1. In PadShift, go to **Settings > Language** and press **Open the folder**. PadShift puts a fresh `english.json` there.
2. Copy it and name the copy after your language, for example `deutsch.json`. PadShift never reads the one called `english.json`.
3. Change `"language"` to the name your language has in itself, for example `"Deutsch"`.
4. Translate the texts on the right of each colon. Leave the names on the left as they are.
5. Save, go back to PadShift and press **Look again**. Choose your language.

Press **Look again** after every change to see it at once.

## Good to know

- **Keep `{0}` and `{1}`.** PadShift puts a name or a number there. You can move them, and each must stay in the text.
- **Leave out what you have not done.** Missing texts, and texts with a wrong gap, stay English. PadShift shows how many are left.
- **Keep it short.** Texts up to 40 % longer than the English ones fit. Labels and buttons have the least room.
- **You can skip the rare ones.** `lab_configuration`, `value` and `value_group` only show up for experts.
- A few error messages about damaged files, and names such as DualSense, are always English.
- Languages written from right to left are not laid out properly yet.

- **Words for the keyboard** go into `words.txt` in the same folder, one on each line and the most common first. The on-screen keyboard suggests them before its own English and Greek ones.

A language file only holds text. It cannot run anything.

## Share it

Put your file into `PadShift.Core/assets/languages` in a pull request. The tests check that it can be read. Once it is accepted, everyone gets it with the next version. You can also send the file to someone, who puts it into the same folder.
