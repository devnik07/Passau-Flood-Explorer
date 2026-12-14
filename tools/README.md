# City data preparation

`prepare_city.py` turns official open geodata of Passau into files for the Unity project in `vr/`.

## 1. Download the raw data

All tiles come from the [Bavarian open data portal](https://geodaten.bayern.de/opengeodata/index.html), no login needed. A tile is named after its south-west corner in kilometres (`easting_northing`, EPSG:25832). The study area is 6 x 4 km: easting 826 to 832, northing 5388 to 5392.

| Product | Option on the website | Tiles | Folder |
|---|---|---|---|
| 3D-Gebäudemodelle (LoD2) | Kachel 2km x 2km | `826`, `828`, `830` x `5388`, `5390` (6 files) | `data/raw/lod2/` |
| Digitales Geländemodell 1m (DGM1) | GeoTIFF, Kachel 1km x 1km | every tile from `826_5388` to `831_5391` (24 files) | `data/raw/dgm1/` |
| Digitales Orthophoto RGB 20cm (DOP20) | Kachel 1km x 1km | the same 24 tiles, file names start with `32` | `data/raw/dop20/` |

Keep the original file names. The data of the current version was downloaded on 13 and 14 December 2026; LoD2 is updated weekly, so a later download can differ slightly.

## 2. Run the script

From the repository root (PowerShell, Python 3.12):

```powershell
python -m venv tools\.venv
tools\.venv\Scripts\python.exe -m pip install -r tools\requirements.txt
tools\.venv\Scripts\python.exe tools\prepare_city.py
```

It takes about one and a half minutes, stops with a list if a tile is missing, and prints a report at the end. Study area, photo look and chunk size are set at the top of the script.

## 3. Output (`data/processed/`)

| File | Content |
|---|---|
| `buildings.bytes` | Building meshes in 256 m chunks, binary layout documented in `write_chunks()` |
| `buildings.json` | One record per building: IDs, name, address, category, height, storeys, position, ... |
| `terrain_<tile>.raw` | Six heightmaps of 2 x 2 km, 2049 x 2049, 16 bit |
| `ground_<tile>.jpg` | Six matching aerial photos in original colours, 8192 x 8192 (about 24 cm per pixel) |
| `import_settings.txt` | Numbers to type into Unity, start positions, coordinate conversion |

Terrains and photos are named like the LoD2 tiles, after their south-west corner.

## Good to know

- **Heights** are metres above sea level (DHHN2016) minus 290, so the rivers are at about Y = 1. The terrain contains the river surface, not the river bed.
- **Austria:** the Bavarian data ends at the border. The missing 3.6 % of the terrain in the south-east are interpolated, and there are no 3D buildings.
- **`osmId`** links a building to the dashboard's OpenStreetMap data. It is empty without a match, and several 3D buildings can share one ID.
- **Category "Commercial"** is too broad: the official code 2000 (Wirtschaft oder Gewerbe) also covers many sheds and garages. Use `area` or `osmId` to filter them.
- **`storeys`** is 0 if unknown, which is the case for most buildings.
- **Photo colours:** `PHOTO_SATURATION` and `PHOTO_LIGHTEN` at the top of the script can mute the photo, for example if data colours don't stand out enough. After a re-run, only the `ground_<tile>.jpg` files change. Replace them in the Unity project and keep their `.meta` files.

## Sources

- Buildings, terrain, aerial photo: Bayerische Vermessungsverwaltung, www.geodaten.bayern.de, CC BY 4.0, data modified
- OpenStreetMap IDs and some names: © OpenStreetMap contributors, ODbL
