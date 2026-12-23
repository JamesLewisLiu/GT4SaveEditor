# Garage compatibility: validation and handoff

Work on `feature/ps2-garage-compatibility`, based on `feature/asia-china-saves` (`ba2b671`). The editor uses the existing PDTools submodule. No game files, memory cards or personal saves belong in this repository.

## Findings

- The active car lives in the main profile. A list entry can exist without a separate parked record. A garage can also have gaps: occupied count is not the last index. The list now checks every slot, including 999.
- The pinned [PDTools garage reader](https://github.com/Nenkai/PDTools/blob/d31c442b/PDTools.SaveFile/GT4/GarageFileHeader.cs) operates on its input, including failed reads. The editor instead reads a detached copy, requires a matching garage ID, checksum and car code, and replaces only the selected slot after a write/read byte comparison. A no-op keeps the original bytes. Do not parallelize these calls: this PDTools version shares random-generator state.
- [GT4 save format notes](https://github.com/matt-pulsipher/GT4-revisited/blob/861d9ad6a3eb934d69be9957feac513276443e8a/docs/formats/save.md) describe truncated integer conversion and operand-sensitive multiplication. The [EE multiplier model](https://github.com/matt-pulsipher/GT3-revisited/blob/16fccc340296ced0b0ea3c268cde6ae3c30ea89f/src/base/ee_float.cpp) accounts for an occasional lost carry. The editor checks console arithmetic first, then a truncating emulator and legacy PDTools. The first validated mode is reused on write. Arithmetic references: [PS2 conversion results](https://github.com/unknownbrackets/ps2autotests/blob/master/tests/cpu/ee_fpu/convert.expected) and [known multiplier results](https://github.com/matt-pulsipher/GT3-revisited/blob/16fccc340296ced0b0ea3c268cde6ae3c30ea89f/tests/test_ee_float.cpp).
- Retail has 0x178-byte sheets and a 0x4B8-byte record within a 0x500-byte slot. Online has additional sheet data (0x190 per sheet) and a 0x540-byte slot. The Online checksum length of 0x500 is inferred from the serialized layout, **not confirmed on a real Online save**. The reader does not waive checksum failures. Retail/Online conversion still discards parked tuning.
- The [public US sample from issue 7](https://github.com/Nenkai/GT4SaveEditor/issues/7) has matching file IDs but zero occupied cars. It exercises loading only. Generated records test consistency, not a measured real-world recovery rate.

## Reproduce

Initialize the pinned submodule with `git submodule update --init` and use .NET 9. Run from the repository root:

```
dotnet run --project Garage.Tests -c Release
```

The runner checks EE results, stock PDTools interoperability, failed and cancelled edits, 1,000 mixed records and a full directory save/reload for each of eight filenames. It uses temporary directories. On Windows it also opens the car editor, switches sheets and applies three different engine values. Actions runs these checks before publishing the Windows x64 artifact.

## When a populated save arrives

1. Use a **copy** of the extracted directory with its original `*GAMEDATA` and `garage` files from one save. For PCSX2, extract the save from a copy of the memory card, not a save state. Keep all inputs outside the checkout. Record disc, hardware/emulator version, and any non-default rounding settings.
2. Run `dotnet run --project Garage.Tests -c Release -- /path/to/extracted-folder` for a read-only count by status. Release avoids PDTools debug dumps. A car with no data is not a failed read. Report counts separately for each version.
3. In the editor, open one **Ready** parked car, cancel, reopen, then change a single known setting. Apply and save to a new directory. Reopen both copies and compare that car and its neighbors. On a spare card, load the edited copy, drive the car, check sheets A/B/C, save in-game and reload. Do not overwrite the original.
4. For a rejected car, keep the original and a second copy made after switching to that car in-game. Note the index and car name. Compare the active car against the original listing. Do not override validation or publish the saves. Record real PS2, PCSX2 and Online results separately before claiming compatibility.
