"""Prepare the official Bavarian geodata of Passau for the Unity VR project.

Input  (tools/data/raw/, see README.md for the download):
    lod2/   CityGML building tiles    (2 x 2 km)
    dgm1/   terrain GeoTIFF tiles     (1 x 1 km, 1 m grid)
    dop20/  aerial photo tiles        (1 x 1 km, 0.2 m pixels)
    plus the dashboard's OpenStreetMap export, used only to look up OSM IDs.

Output (tools/data/processed/):
    buildings.bytes      chunk meshes, binary layout see write_chunks()
    buildings.json       one record per building
    terrain_<tile>.raw   16 bit heightmaps for Unity's "Import Raw", 2 x 2 km each
    ground_<tile>.jpg    matching aerial photos, colours adjustable below
    import_settings.txt  numbers to type into Unity

Coordinates: Unity X = easting - ORIGIN_E, Z = northing - ORIGIN_N (EPSG:25832),
Y = height above sea level (DHHN2016) - BASE_HEIGHT. One Unity unit is one metre.

Run from anywhere:  tools/.venv/Scripts/python.exe tools/prepare_city.py
"""

import json
import struct
import sys
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict
from pathlib import Path

import mapbox_earcut
import numpy as np
import rasterio
from PIL import Image
from pyproj import Transformer
from rasterio.fill import fillnodata
from shapely import STRtree, make_valid, transform
from shapely.geometry import Point, Polygon, shape
from shapely.ops import unary_union

# --- Configuration -----------------------------------------------------------

# Study area in kilometres (EPSG:25832). The end values are exclusive.
EAST_KM = (826, 832)
NORTH_KM = (5388, 5392)

BASE_HEIGHT = 290.0        # metres above sea level at Unity Y = 0
CHUNK_SIZE = 256.0         # edge length of a building chunk in metres
TERRAIN_KM = 2             # edge length of one Unity terrain in kilometres
HEIGHTMAP_SIZE = 2049      # samples per terrain and direction, Unity needs 2^n + 1
PHOTO_SIZE = 8192          # pixels per terrain and direction
PHOTO_SATURATION = 1.0     # 0 = grey, 1 = original colours
PHOTO_LIGHTEN = 0.0        # 0 = original, 1 = completely white
OSM_MIN_OVERLAP = 0.5      # overlap relative to the smaller of the two outlines

TOOLS = Path(__file__).resolve().parent
RAW = TOOLS / "data" / "raw"
OUT = TOOLS / "data" / "processed"
OSM_FILE = TOOLS.parent / "dashboard" / "Assets" / "Data" / "PassauMap.json"

WEST, EAST = EAST_KM[0] * 1000, EAST_KM[1] * 1000
SOUTH, NORTH = NORTH_KM[0] * 1000, NORTH_KM[1] * 1000
WIDTH, LENGTH = EAST - WEST, NORTH - SOUTH
ORIGIN_E, ORIGIN_N = (WEST + EAST) / 2, (SOUTH + NORTH) / 2

# South-west corners of the Unity terrains in kilometres, named like the LoD2 tiles.
TERRAIN_TILES = [(e, n) for n in range(*NORTH_KM, TERRAIN_KM) for e in range(*EAST_KM, TERRAIN_KM)]

# Names from the official AdV code list BuildingFunctionTypeAdV.xml. 31001_2465 was
# removed from the current list in 2020 but still occurs in the data.
FUNCTION_NAMES = {
    "31001_1000": "Wohngebäude",
    "31001_2000": "Gebäude für Wirtschaft oder Gewerbe",
    "31001_2072": "Jugendherberge",
    "31001_2461": "Parkhaus",
    "31001_2463": "Garage",
    "31001_2465": "Tiefgarage",
    "31001_2523": "Umformer",
    "31001_3000": "Gebäude für öffentliche Zwecke",
    "31001_3012": "Rathaus",
    "31001_3017": "Kreisverwaltung",
    "31001_3020": "Gebäude für Bildung und Forschung",
    "31001_3031": "Schloss",
    "31001_3038": "Burg, Festung",
    "31001_3041": "Kirche",
    "31001_3043": "Kapelle",
    "31001_3046": "Moschee",
    "31001_3048": "Kloster",
    "31001_3051": "Krankenhaus",
    "31001_3052": "Heilanstalt, Pflegeanstalt, Pflegestation",
    "31001_3065": "Kinderkrippe, Kindergarten, Kindertagesstätte",
    "31001_3071": "Polizei",
    "31001_3072": "Feuerwehr",
    "31001_3075": "Justizvollzugsanstalt",
    "31001_3091": "Bahnhofsgebäude",
    "31001_9998": "Nach Quellenlage nicht zu spezifizieren",
    "51007_1500": "Historische Mauer",
    "51009_1610": "Überdachung",
    "51009_1700": "Mauer",
    "53001_1800": "Brücke",
    "53009_2050": "Wehr",
}
# Garages and transformer stations are "Other", although their codes start with 2.
OTHER_FUNCTIONS = {"31001_2463", "31001_2465", "31001_2523"}

CITY = "{http://www.opengis.net/citygml/1.0}"
BLDG = "{http://www.opengis.net/citygml/building/1.0}"
GML = "{http://www.opengis.net/gml}"
GEN = "{http://www.opengis.net/citygml/generics/1.0}"
XAL = "{urn:oasis:names:tc:ciq:xsdschema:xAL:2.0}"


def categorize(function):
    """Map an official function code to the dashboard's BuildingCategory names."""
    object_type, _, code = function.partition("_")
    if object_type == "31001" and function not in OTHER_FUNCTIONS:
        return {"1": "Residential", "2": "Commercial", "3": "Public"}.get(code[:1], "Other")
    return "Other"


# --- Input check -------------------------------------------------------------

def input_files():
    """Return the paths of all required tiles and stop if one is missing."""
    km = [(e, n) for n in range(*NORTH_KM) for e in range(*EAST_KM)]
    files = {
        "lod2": [RAW / "lod2" / f"{e}_{n}.gml" for e, n in km if e % 2 == 0 and n % 2 == 0],
        "dgm1": [RAW / "dgm1" / f"{e}_{n}.tif" for e, n in km],
        "dop20": [RAW / "dop20" / f"32{e}_{n}.tif" for e, n in km],
    }
    missing = [p for paths in files.values() for p in paths if not p.exists()]
    if not OSM_FILE.exists():
        missing.append(OSM_FILE)
    if missing:
        sys.exit("Missing input files:\n  " + "\n  ".join(map(str, missing)))
    return files


# --- Terrain -----------------------------------------------------------------

class Terrain:
    """1 m height grid of the study area. Row 0 is the northern edge."""

    def __init__(self, paths):
        grid = np.full((LENGTH, WIDTH), np.nan, dtype=np.float32)
        for path in paths:
            with rasterio.open(path) as src:
                data = src.read(1)
                data[data == src.nodata] = np.nan
                # Tiles at the state border can be smaller than 1 x 1 km.
                row = round(NORTH - src.bounds.top)
                col = round(src.bounds.left - WEST)
            grid[row:row + data.shape[0], col:col + data.shape[1]] = data
        self.known = ~np.isnan(grid)
        # Bavarian data ends at the Austrian border: interpolate the gap.
        self.grid = fillnodata(np.nan_to_num(grid, nan=0.0), mask=self.known.astype(np.uint8),
                               max_search_distance=2000, smoothing_iterations=2)

    def height(self, easting, northing):
        """Bilinear height. Cell values are located at the cell centres."""
        col = np.clip(np.asarray(easting) - WEST - 0.5, 0, WIDTH - 1)
        row = np.clip(NORTH - np.asarray(northing) - 0.5, 0, LENGTH - 1)
        c0 = np.minimum(col.astype(int), WIDTH - 2)
        r0 = np.minimum(row.astype(int), LENGTH - 2)
        fc, fr = col - c0, row - r0
        g = self.grid
        return ((g[r0, c0] * (1 - fc) + g[r0, c0 + 1] * fc) * (1 - fr)
                + (g[r0 + 1, c0] * (1 - fc) + g[r0 + 1, c0 + 1] * fc) * fr)


def write_heightmaps(terrain):
    """Write terrain_<tile>.raw (little-endian uint16, first row = south).

    All tiles share one height range and the samples on common edges, so they fit
    together without gaps. Returns the height range.
    """
    size = TERRAIN_KM * 1000
    tiles = {}
    for e, n in TERRAIN_TILES:
        eastings = np.linspace(e * 1000, e * 1000 + size, HEIGHTMAP_SIZE)
        northings = np.linspace(n * 1000, n * 1000 + size, HEIGHTMAP_SIZE)
        tiles[e, n] = np.stack([terrain.height(eastings, np.full_like(eastings, y))
                                for y in northings])
    low = float(np.floor(min(h.min() for h in tiles.values())))
    high = float(np.ceil(max(h.max() for h in tiles.values())))
    for (e, n), heights in tiles.items():
        values = np.round((heights - low) / (high - low) * 65535).astype("<u2")
        values.tofile(OUT / f"terrain_{e}_{n}.raw")
    return low, high


# --- Aerial photo ------------------------------------------------------------

def write_photos():
    """Write ground_<tile>.jpg, one photo per terrain."""
    size = 5000  # pixels per source tile
    for e, n in TERRAIN_TILES:
        mosaic = np.zeros((TERRAIN_KM * size, TERRAIN_KM * size, 3), dtype=np.uint8)
        for i in range(TERRAIN_KM):
            for j in range(TERRAIN_KM):
                with rasterio.open(RAW / "dop20" / f"32{e + i}_{n + j}.tif") as src:
                    row, col = (TERRAIN_KM - 1 - j) * size, i * size
                    mosaic[row:row + size, col:col + size] = np.moveaxis(src.read([1, 2, 3]), 0, -1)
        image = Image.fromarray(mosaic).resize((PHOTO_SIZE, PHOTO_SIZE), Image.Resampling.LANCZOS)
        if PHOTO_SATURATION != 1:
            image = Image.blend(image.convert("L").convert("RGB"), image, PHOTO_SATURATION)
        if PHOTO_LIGHTEN != 0:
            image = Image.blend(image, Image.new("RGB", image.size, "white"), PHOTO_LIGHTEN)
        image.save(OUT / f"ground_{e}_{n}.jpg", quality=90)


# --- Buildings ---------------------------------------------------------------

def read_ring(ring):
    points = np.array(ring.find(f".//{GML}posList").text.split(), dtype=float).reshape(-1, 3)
    return points[:-1]  # the last point repeats the first one


def to_unity(points):
    """Easting, northing, height -> Unity x, y, z."""
    return np.column_stack([points[:, 0] - ORIGIN_E, points[:, 2] - BASE_HEIGHT,
                            points[:, 1] - ORIGIN_N])


def triangulate(rings):
    """Triangulate a planar 3D polygon (outer ring + holes).

    Returns Unity vertices and triangle indices, front faces pointing outwards.
    """
    outer = rings[0] - rings[0][0]
    normal = np.cross(outer, np.roll(outer, -1, axis=0)).sum(axis=0)  # Newell's method
    if np.linalg.norm(normal) < 1e-6:
        return None
    points = np.concatenate(rings)
    # Drop the axis the polygon faces most, so that the 2D shape keeps its area.
    flat = np.delete(points - points[0], np.argmax(np.abs(normal)), axis=1)
    ring_ends = np.cumsum([len(r) for r in rings]).astype(np.uint32)
    triangles = mapbox_earcut.triangulate_float64(flat, ring_ends).reshape(-1, 3).astype(np.int32)

    vertices = to_unity(points)
    outward = normal[[0, 2, 1]]
    a, b, c = (vertices[triangles[:, i]] for i in range(3))
    facing = np.cross(b - a, c - a) @ outward
    triangles = triangles[np.abs(facing) > 1e-9]
    facing = facing[np.abs(facing) > 1e-9]
    # In Unity, the cross product of the edges has to point towards the viewer.
    triangles[facing < 0] = triangles[facing < 0][:, ::-1]
    return (vertices, triangles) if len(triangles) else None


def text(element, path, default=""):
    found = element.find(path)
    return found.text.strip() if found is not None and found.text else default


def parse_building(element, stats):
    attributes = {a.get("name"): text(a, f"{GEN}value")
                  for a in element.findall(f"{GEN}stringAttribute")}
    vertices, triangles, count = [], [], 0
    for surface in ("RoofSurface", "WallSurface"):  # floors are never visible
        for node in element.iter(BLDG + surface):
            for polygon in node.iter(GML + "Polygon"):
                rings = [read_ring(polygon.find(GML + "exterior"))]
                rings += [read_ring(r) for r in polygon.findall(GML + "interior")]
                mesh = triangulate(rings)
                if mesh is None:
                    stats["degenerate polygons skipped"] += 1
                    continue
                vertices.append(mesh[0])
                triangles.append(mesh[1] + count)
                count += len(mesh[0])
    footprint = []
    for node in element.iter(BLDG + "GroundSurface"):
        for polygon in node.iter(GML + "Polygon"):
            outer = read_ring(polygon.find(GML + "exterior"))[:, :2]
            holes = [read_ring(r)[:, :2] for r in polygon.findall(GML + "interior")]
            footprint.append(make_valid(Polygon(outer, holes)))
    footprint = unary_union(footprint)
    if not vertices or footprint.is_empty:
        stats["buildings without geometry skipped"] += 1
        return None

    function = text(element, f"{BLDG}function")
    centre = footprint.centroid
    return {
        "vertices": np.concatenate(vertices),
        "triangles": np.concatenate(triangles),
        "footprint": footprint,
        "record": {
            "index": -1,
            "id": element.get(GML + "id"),
            "osmId": "",
            "name": text(element, f"{GML}name"),
            "address": text(element, f".//{XAL}ThoroughfareName"),
            "category": categorize(function),
            "functionCode": function,
            "functionName": FUNCTION_NAMES.get(function, ""),
            "height": float(text(element, f"{BLDG}measuredHeight", "0")),
            "groundHeight": float(attributes["HoeheGrund"]),
            "storeys": int(text(element, f"{BLDG}storeysAboveGround", "0")),  # 0 = unknown
            "area": round(footprint.area, 1),
            "x": round(centre.x - ORIGIN_E, 2),
            "z": round(centre.y - ORIGIN_N, 2),
        },
    }


def read_buildings(paths, stats):
    buildings, seen = [], set()
    for path in paths:
        for _, element in ET.iterparse(path):
            if element.tag != CITY + "cityObjectMember":
                continue
            for node in element.findall(BLDG + "Building"):
                building = parse_building(node, stats)
                if building is None:
                    continue
                if building["record"]["id"] in seen:
                    stats["duplicate buildings skipped"] += 1
                    continue
                seen.add(building["record"]["id"])
                buildings.append(building)
            element.clear()
    return buildings


# --- OpenStreetMap IDs -------------------------------------------------------

def match_osm(buildings):
    """Give each building the ID of the OSM building its outline overlaps most."""
    to_utm = Transformer.from_crs("EPSG:4326", "EPSG:25832", always_xy=True).transform
    features = json.loads(OSM_FILE.read_text(encoding="utf-8"))["features"]
    osm = [(f, make_valid(transform(shape(f["geometry"]), to_utm, interleaved=False))) for f in features
           if f["properties"].get("building", "no") != "no"
           and f["geometry"]["type"] in ("Polygon", "MultiPolygon")]
    outlines = [outline for _, outline in osm]
    tree = STRtree(outlines)

    matched, offsets = set(), []
    for building in buildings:
        footprint = building["footprint"]
        best, best_overlap = None, 0.0
        for i in tree.query(footprint):
            overlap = footprint.intersection(outlines[i]).area
            if overlap > best_overlap:
                best, best_overlap = i, overlap
        if best is None or best_overlap < OSM_MIN_OVERLAP * min(footprint.area, outlines[best].area):
            continue
        feature, outline = osm[best]
        building["record"]["osmId"] = feature["id"]
        building["record"]["name"] = building["record"]["name"] or feature["properties"].get("name", "")
        matched.add(feature["id"])
        if best_overlap / footprint.union(outline).area > 0.8:
            a, b = footprint.centroid, outline.centroid
            offsets.append((a.x - b.x, a.y - b.y))

    area = Polygon([(WEST, SOUTH), (EAST, SOUTH), (EAST, NORTH), (WEST, NORTH)])
    inside = sum(area.contains(o.centroid) for o in outlines)
    return {
        "3D buildings with an OSM ID": sum(bool(b["record"]["osmId"]) for b in buildings),
        "OSM buildings in the study area": inside,
        "OSM buildings with at least one 3D building": len(matched),
        "median offset LoD2 - OSM in metres (east, north)":
            tuple(round(float(v), 2) for v in np.median(offsets, axis=0)),
    }, {f["id"]: o for f, o in osm}


# --- Output ------------------------------------------------------------------

def write_chunks(buildings):
    """Sort the buildings into square chunks and write buildings.bytes / buildings.json.

    Layout (little-endian, readable with C# BinaryReader):
        int chunkCount
        per chunk:
            int buildingCount, int vertexCount, int indexCount
            buildingCount x 5 int: buildingIndex, firstVertex, vertexCount,
                                   firstTriangle, triangleCount
            vertexCount x 3 float: x, y, z
            indexCount x int:      indices relative to the chunk
    """
    chunks = defaultdict(list)
    for building in buildings:
        record = building["record"]
        chunks[int((record["z"] + LENGTH / 2) // CHUNK_SIZE),
               int((record["x"] + WIDTH / 2) // CHUNK_SIZE)].append(building)

    records, largest = [], 0
    with open(OUT / "buildings.bytes", "wb") as file:
        file.write(struct.pack("<i", len(chunks)))
        for key in sorted(chunks):
            table, vertices, triangles = [], [], []
            vertex_count = triangle_count = 0
            for building in chunks[key]:
                building["record"]["index"] = len(records)
                records.append(building["record"])
                v, t = building["vertices"], building["triangles"]
                table.append((len(records) - 1, vertex_count, len(v), triangle_count, len(t)))
                vertices.append(v)
                triangles.append(t + vertex_count)
                vertex_count += len(v)
                triangle_count += len(t)
            largest = max(largest, vertex_count)
            file.write(struct.pack("<3i", len(table), vertex_count, triangle_count * 3))
            file.write(np.array(table, dtype="<i4").tobytes())
            file.write(np.concatenate(vertices).astype("<f4").tobytes())
            file.write(np.concatenate(triangles).astype("<i4").tobytes())
    (OUT / "buildings.json").write_text(
        json.dumps({"buildings": records}, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8")
    return len(chunks), largest


def free_spot(target, tree, footprints, clearance=6.0):
    """Closest point to target that keeps some distance to all buildings."""
    for radius in range(0, 200, 2):
        for angle in np.linspace(0, 2 * np.pi, max(1, radius * 2), endpoint=False):
            point = Point(target.x + radius * np.cos(angle), target.y + radius * np.sin(angle))
            near = tree.query(point.buffer(clearance))
            if all(footprints[i].distance(point) >= clearance for i in near):
                return point
    return target


def write_settings(terrain, low, high, buildings, osm_outlines):
    footprints = [b["footprint"] for b in buildings]
    tree = STRtree(footprints)
    size = TERRAIN_KM * 1000
    places = {
        "Cathedral (Dom St. Stephan)": osm_outlines["way/24771505"].centroid,
        "Old customs house / town hall": osm_outlines["way/113618777"].centroid,
        "Dreifluesseck (approximate)": Point(830180, 5389755),
    }
    lines = [
        "Numbers for Unity (1 unit = 1 metre)", "",
        "FOR EVERY TERRAIN: Terrain Settings > Import Raw... > terrain_<tile>.raw",
        "  Depth               Bit 16",
        f"  Resolution          {HEIGHTMAP_SIZE}",
        "  Byte Order          Windows",
        "  Flip Vertically     off",
        f"  Terrain Size        X {size}   Y {high - low:g}   Z {size}",
        "", "FOR EVERY TERRAIN LAYER: ground_<tile>.jpg",
        f"  Tiling Size         X {size}   Y {size}",
        "  Tiling Offset       X 0   Y 0",
        "", "TRANSFORM POSITIONS of the terrains",
        *(f"  {e}_{n}            X {e * 1000 - ORIGIN_E:5g}   Y {low - BASE_HEIGHT:g}"
          f"   Z {n * 1000 - ORIGIN_N:5g}" for e, n in TERRAIN_TILES),
        "", "START POSITIONS for the XR Origin (Y is the ground height)",
    ]
    for name, target in places.items():
        spot = free_spot(target, tree, footprints)
        y = float(terrain.height(spot.x, spot.y)) - BASE_HEIGHT
        lines.append(f"  {name:32} X {spot.x - ORIGIN_E:.1f}   Y {y:.1f}   Z {spot.y - ORIGIN_N:.1f}")
    lines += ["", "COORDINATES (EPSG:25832, heights in DHHN2016)",
              f"  easting  = X + {ORIGIN_E:.0f}",
              f"  northing = Z + {ORIGIN_N:.0f}",
              f"  height above sea level = Y + {BASE_HEIGHT:g}"]
    (OUT / "import_settings.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")


def check_ground_contact(terrain, buildings):
    """Largest gap between each building's base and the terrain below its outline.

    Bridges and walls (not object type 31001) are left out, bridges do hang in the air.
    """
    gaps = []
    for building in buildings:
        if not building["record"]["functionCode"].startswith("31001"):
            continue
        points = np.concatenate([np.array(g.exterior.coords) for g in
                                 getattr(building["footprint"], "geoms", [building["footprint"]])
                                 if g.geom_type == "Polygon"])
        ground = terrain.height(points[:, 0], points[:, 1])
        gaps.append(building["record"]["groundHeight"] - float(ground.min()))
    return np.array(gaps)


def main():
    files = input_files()
    OUT.mkdir(parents=True, exist_ok=True)
    stats = Counter()

    print("Terrain ...")
    terrain = Terrain(files["dgm1"])
    low, high = write_heightmaps(terrain)
    print("Aerial photos ...")
    write_photos()
    print("Buildings ...")
    buildings = read_buildings(files["lod2"], stats)
    print("OpenStreetMap IDs ...")
    osm_report, osm_outlines = match_osm(buildings)
    chunk_count, largest = write_chunks(buildings)
    write_settings(terrain, low, high, buildings, osm_outlines)
    gaps = check_ground_contact(terrain, buildings)

    print("\n--- Report ---")
    print(f"Terrain height range: {low:g} to {high:g} m above sea level")
    print(f"Terrain cells without data (interpolated): {100 * (1 - terrain.known.mean()):.1f} %")
    print(f"Buildings: {len(buildings)} in {chunk_count} chunks, "
          f"largest chunk {largest} vertices")
    print(f"Triangles: {sum(len(b['triangles']) for b in buildings)}")
    print("Categories:", dict(Counter(b["record"]["category"] for b in buildings)))
    unknown = {b["record"]["functionCode"] for b in buildings} - FUNCTION_NAMES.keys()
    print("Unknown function codes:", unknown or "none")
    print(f"Buildings more than 0.5 m above the terrain: {(gaps > 0.5).sum()} "
          f"(largest gap {gaps.max():.1f} m)")
    for key, value in {**osm_report, **stats}.items():
        print(f"{key}: {value}")
    print(f"Output: {OUT}")


if __name__ == "__main__":
    main()
