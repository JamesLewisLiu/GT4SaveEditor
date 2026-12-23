# GT4SaveEditor

Save Editor for Gran Turismo 4. Allows progress editing, car editing, hybridding and more.

Decrypts and encrypts the countless layers of save encryptions. Only took 18 years.

## Supported saves

Open or drop an extracted save directory containing the game data file and `garage`. Back up the original directory first. The title shows the detected disc. **Save** keeps that disc's filename; **Save To Another Region** writes a converted copy.

| Retail disc | Game data filename |
| --- | --- |
| Asia (Traditional Chinese) | `BISCAJ-30007GAMEDATA` |
| Mainland China (Simplified Chinese) | `BCSCCS-60002GAMEDATA` |
| Japan | `BISCPS-17001GAMEDATA` |
| Korea | `BKSCKA-30001GAMEDATA` |
| Europe | `BESCES-51719GAMEDATA` |
| USA | `BASCUS-97328GAMEDATA` |

The US and Japanese GT4 Online test versions are also supported. The Japanese retail and Online editions use different car databases. Regional conversion does not replace cars unavailable in the target version.

## Features & Roadmap

- [x] Decrypting/Encrypting
- [x] Unpacking/Repacking
- [x] Editing Money
- [x] Managing the Used Car Dealership (changing current week, toggling/untoggling available cars)
- [x] Editing Game Settings
- [x] Editing current and verified parked cars (settings A/B/C, parts and condition)
- [x] Garage management
- [x] Event Progress Management
- [x] Stats Editing
- [x] Exporting saves to different regions
- [ ] Buttons to quickly set overall progress

## Editing parked cars

Back up both files together. In **Garage**, select one car and choose **Edit selected car**. Edit sheets A/B/C or condition, then **Apply** and **Save** to a separate directory. **Cancel** or closing the dialog discards the edit.

| Tuning | Meaning |
| --- | --- |
| Current | The active car in the main save. |
| Ready | A parked record passed its checksum and matched the listed car. |
| No data | No separate tuning record. Drive the car and save in-game first. |
| Invalid / Mismatch | Editing is blocked. Check that both files came from the same save. If possible, drive the car and save again. |

The reader supports PS2-style arithmetic, emulator truncation and records from older PDTools. Keep your emulator settings unchanged. Real populated saves still need in-game testing; Online parked-car support is experimental. Converting between retail and Online still clears parked tuning in the converted copy.

See [garage compatibility and validation](GARAGE.md) for the test procedure and remaining checks.
