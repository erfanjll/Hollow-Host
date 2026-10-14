import os
import sys
import hashlib
import numpy as np
from PIL import Image
from scipy.ndimage import label, find_objects, binary_dilation

def generate_unity_id(name_str):
    h = hashlib.md5(name_str.encode('utf-8')).hexdigest()
    int_id = int(h[:16], 16)
    if int_id >= 2**63:
        int_id -= 2**64
    sprite_id = h
    return int_id, sprite_id

def extract_box(arr, x0, y0, x1, y1, min_px=20):
    sub = arr[y0:y1, x0:x1].copy()
    mask = sub[:, :, 3] > 15
    lab, num = label(mask)
    if num == 0:
        return None
    sizes = [np.count_nonzero(lab == (i+1)) for i in range(num)]
    max_idx = np.argmax(sizes) + 1
    if sizes[max_idx - 1] < min_px:
        return None
    comp_mask = (lab == max_idx)
    comp_dil = binary_dilation(comp_mask, iterations=3)
    sub[~comp_dil] = 0
    nz_y, nz_x = np.where(sub[:, :, 3] > 2)
    if len(nz_y) == 0:
        return None
    ty0, ty1 = nz_y.min(), nz_y.max() + 1
    tx0, tx1 = nz_x.min(), nz_x.max() + 1
    cropped = sub[ty0:ty1, tx0:tx1]
    padded = np.zeros((cropped.shape[0] + 4, cropped.shape[1] + 4, 4), dtype=np.uint8)
    padded[2:-2, 2:-2] = cropped
    return padded

def extract_dark_back1():
    im = Image.open('Assets/Sprites/TileSets/Dark-Back1.png')
    arr = np.array(im)
    # clean stray lines
    arr[575:595, 260:285, 3] = 0
    arr[382:392, 690:755, 3] = 0
    arr[420:585, 1020:1040, 3] = 0
    arr[810:1005, 1030:1040, 3] = 0

    boxes = [
        # Row 0 (Ground & Stalactites)
        ("DarkBack1_Ground_Long_01", 15, 35, 760, 175),
        ("DarkBack1_Island_Stalactite_01", 775, 45, 970, 175),
        ("DarkBack1_Island_Stalactite_02", 975, 45, 1115, 175),
        ("DarkBack1_Hanging_Stalactite_01", 1120, 45, 1270, 190),
        ("DarkBack1_Hanging_Spike_01", 1275, 45, 1365, 195),
        ("DarkBack1_Hanging_Rock_01", 1370, 45, 1520, 175),

        # Row 1 (Platforms, Islands & Ramp)
        ("DarkBack1_Platform_Hanging_Large", 15, 170, 470, 370),
        ("DarkBack1_Island_Small_01", 485, 185, 620, 265),
        ("DarkBack1_Island_Small_02", 630, 185, 755, 275),
        ("DarkBack1_Island_Medium_01", 490, 275, 700, 380),
        ("DarkBack1_Island_Medium_02", 705, 270, 920, 390),
        ("DarkBack1_Island_Small_03", 780, 185, 920, 275),
        ("DarkBack1_Ledge_Column_Top", 935, 185, 1035, 250),
        ("DarkBack1_Pillar_Column_Block", 935, 250, 1035, 380),
        ("DarkBack1_Platform_Floating_Rock", 1040, 185, 1220, 305),
        ("DarkBack1_Ground_Ramp_Slope_Giant", 1045, 150, 1520, 375),

        # Row 2 (Bridges, Arches & Stairs)
        ("DarkBack1_Bridge_Rope_01", 20, 410, 340, 575),
        ("DarkBack1_Gate_Arch_Banner_01", 345, 405, 615, 575),
        ("DarkBack1_Bridge_Small_01", 620, 440, 800, 555),
        ("DarkBack1_Gate_Double_Arch_01", 810, 405, 1020, 585),
        ("DarkBack1_Stairs_Short_01", 1050, 420, 1180, 540),
        ("DarkBack1_Stairs_Long_01", 1140, 430, 1375, 585),
        ("DarkBack1_Stairs_Medium_01", 1320, 440, 1485, 585),

        # Row 3 (Structures & Traps)
        ("DarkBack1_Pillar_Banner_HalfArch", 40, 605, 140, 780),
        ("DarkBack1_Trap_Platform_Spikes", 165, 645, 335, 775),
        ("DarkBack1_Altar_Brazier_Torch", 350, 615, 470, 775),
        ("DarkBack1_Platform_Hanging_Chains", 490, 595, 640, 775),
        ("DarkBack1_Island_Bush_Rock", 650, 640, 770, 775),
        ("DarkBack1_Pillar_Banner_Stand", 765, 615, 865, 780),
        ("DarkBack1_Platform_Spike_Stalactite", 875, 615, 1035, 775),
        ("DarkBack1_Island_Small_Float_01", 1050, 635, 1160, 755),
        ("DarkBack1_Island_Small_Float_02", 1165, 680, 1260, 765),
        ("DarkBack1_Trap_Spike_Block", 1370, 625, 1485, 775),

        # Row 4 (Architectural Props)
        ("DarkBack1_Prop_Ruined_Pillar", 25, 810, 85, 995),
        ("DarkBack1_Prop_Ruined_Arch", 90, 810, 220, 995),
        ("DarkBack1_Prop_Twisted_Dead_Tree", 220, 810, 410, 995),
        ("DarkBack1_Prop_Banner_Pole_Tall_01", 420, 800, 470, 995),
        ("DarkBack1_Prop_Banner_Pole_Tall_02", 480, 805, 550, 995),
        ("DarkBack1_Prop_Brazier_FireStand", 560, 850, 635, 995),
        ("DarkBack1_Prop_Tombstone_Grave", 640, 865, 725, 995),
        ("DarkBack1_Prop_Ruined_Stone_Pile", 720, 865, 845, 995),
        ("DarkBack1_Prop_Hanging_Lantern", 850, 840, 935, 995),
        ("DarkBack1_Prop_Banner_Stand_Cloth", 935, 830, 1015, 995),

        # Row 4 (Foliage & Rubble)
        ("DarkBack1_Foliage_Bush_Prickly_Large", 1050, 825, 1120, 890),
        ("DarkBack1_Foliage_Bush_Prickly_Medium", 1180, 820, 1255, 890),
        ("DarkBack1_Foliage_Bush_Thorny_Big", 1260, 830, 1325, 890),
        ("DarkBack1_Foliage_Bush_Fan_Dense", 1360, 835, 1415, 890),
        ("DarkBack1_Foliage_Bush_Tiny_01", 1325, 850, 1365, 885),
        ("DarkBack1_Foliage_Bush_Round_Small", 1415, 835, 1515, 890),
        ("DarkBack1_Foliage_Bush_Tall_Spiky", 1110, 830, 1175, 940),
        ("DarkBack1_Rock_Chunk_01", 1055, 900, 1110, 940),
        ("DarkBack1_Foliage_Bush_Pointed_01", 1165, 890, 1225, 945),
        ("DarkBack1_Foliage_Bush_Small_02", 1220, 900, 1275, 945),
        ("DarkBack1_Rock_Boulder_Round", 1275, 890, 1335, 945),
        ("DarkBack1_Rock_Cube_Solid", 1330, 890, 1435, 948),
        ("DarkBack1_Prop_Skull_Pebbles", 1440, 895, 1515, 948),
        ("DarkBack1_Rock_Cluster_Large_01", 1055, 935, 1140, 992),
        ("DarkBack1_Rock_Cluster_Ridge_Wide", 1145, 945, 1245, 988),
        ("DarkBack1_Rock_Cluster_Medium_02", 1250, 950, 1308, 985),
        ("DarkBack1_Rock_Pebble_Small_01", 1312, 950, 1345, 980),
        ("DarkBack1_Rock_Mound_Small_02", 1355, 955, 1400, 982),
        ("DarkBack1_Rock_Pebble_Smooth_03", 1415, 945, 1460, 982),
        ("DarkBack1_Rock_Mound_Tiny_04", 1455, 960, 1495, 985),
    ]

    items = []
    for name, x0, y0, x1, y1 in boxes:
        sub = extract_box(arr, x0, y0, x1, y1)
        if sub is None:
            print(f"Error extracting {name}")
            continue
        items.append({
            'name': name,
            'rgba': sub,
            'w': sub.shape[1],
            'h': sub.shape[0]
        })
    return items

def extract_dark_back2():
    im = Image.open('Assets/Sprites/TileSets/Dark-Back2.png')
    arr = np.array(im)
    alpha = arr[:, :, 3]
    mask = alpha > 15
    lab, num = label(mask)
    slices = find_objects(lab)

    # We map components in Dark-Back2
    raw_comps = []
    for idx, s in enumerate(slices):
        if s is None: continue
        px = np.count_nonzero(mask[s] & (lab[s] == (idx+1)))
        if px < 200: continue
        ymin, ymax = s[0].start, s[0].stop
        xmin, xmax = s[1].start, s[1].stop
        raw_comps.append((xmin, ymin, xmax, ymax, idx+1))

    # sort top to bottom, left to right
    raw_comps.sort(key=lambda c: (c[1]//140, c[0]))

    # Descriptive names for all 39 elements
    names = [
        # Row 0
        "DarkBack2_Ground_Long_01",
        "DarkBack2_Island_Floating_01",
        "DarkBack2_Ground_ArchBottom_02",
        "DarkBack2_Pillar_Block_Small_01",
        "DarkBack2_Island_Floating_02",
        "DarkBack2_Island_Grass_Large",
        "DarkBack2_Island_Grass_Medium",

        # Row 1
        "DarkBack2_Ground_Flat_03",
        "DarkBack2_Island_Floating_03",
        "DarkBack2_Ground_Slope_Ramp_01",
        "DarkBack2_Rock_Cube_Small",
        "DarkBack2_Island_Floating_Grass_04",
        "DarkBack2_Hanging_Spike_Island_01",
        "DarkBack2_Hanging_Spike_Island_02",
        "DarkBack2_Hanging_Rock_02",

        # Row 2
        "DarkBack2_Wall_Corner_LShape",
        "DarkBack2_Cliff_Overhang_Platform",
        "DarkBack2_Ceiling_Overhang_Corner",
        "DarkBack2_Pillar_Tall_RedVein",
        "DarkBack2_Pillar_Tall_Plain",
        "DarkBack2_Pillar_Tall_Rune",
        "DarkBack2_Gate_Archway_LargeBanner",
        "DarkBack2_Island_Floating_Grass_05",
        "DarkBack2_Ground_Wide_Grass_04",

        # Row 3
        "DarkBack2_Island_Floating_Grass_06",
        "DarkBack2_Ledge_Platform_ClothBanner",
        "DarkBack2_Bridge_Suspension_Rope",
        "DarkBack2_Pillar_Banner_Stand_02",
        "DarkBack2_Prop_Banner_Hanging_01",
        "DarkBack2_Prop_Banner_Hanging_02",
        "DarkBack2_Prop_Banner_Hanging_03",
        "DarkBack2_Prop_Flagpole_WindBanner",

        # Row 4
        "DarkBack2_Platform_Stair_Cliff_Large",
        "DarkBack2_Prop_Brazier_Flame_02",
        "DarkBack2_Gate_Gothic_RuinedArch",
        "DarkBack2_Ground_Slope_Chunk_02",
        "DarkBack2_Ground_Stepped_StairRock",
        "DarkBack2_Ledge_Small_01",
        "DarkBack2_Ledge_Small_02",
    ]

    items = []
    for i, comp in enumerate(raw_comps):
        xmin, ymin, xmax, ymax, lab_id = comp
        name = names[i] if i < len(names) else f"DarkBack2_Item_{i+1:02d}"
        
        # extract exact component pixels
        sub = arr[ymin:ymax, xmin:xmax].copy()
        sub_lab = (lab[ymin:ymax, xmin:xmax] == lab_id)
        sub_dil = binary_dilation(sub_lab, iterations=3)
        sub[~sub_dil] = 0
        
        nz_y, nz_x = np.where(sub[:, :, 3] > 2)
        if len(nz_y) == 0: continue
        ty0, ty1 = nz_y.min(), nz_y.max() + 1
        tx0, tx1 = nz_x.min(), nz_x.max() + 1
        cropped = sub[ty0:ty1, tx0:tx1]
        padded = np.zeros((cropped.shape[0] + 4, cropped.shape[1] + 4, 4), dtype=np.uint8)
        padded[2:-2, 2:-2] = cropped
        
        items.append({
            'name': name,
            'rgba': padded,
            'w': padded.shape[1],
            'h': padded.shape[0]
        })
    return items

def pack_sprites_atlas(items, atlas_w=2048, margin=8):
    # Shelf-packing algorithm with margin
    current_x = margin
    current_y = margin
    row_height = 0
    placements = []
    
    # Sort items by height descending for efficient packing
    sorted_indices = sorted(range(len(items)), key=lambda i: items[i]['h'], reverse=True)
    
    # Calculate required height
    temp_x = margin
    temp_y = margin
    temp_rh = 0
    for idx in sorted_indices:
        item = items[idx]
        w, h = item['w'], item['h']
        if temp_x + w + margin > atlas_w:
            temp_x = margin
            temp_y += temp_rh + margin
            temp_rh = 0
        temp_x += w + margin
        if h > temp_rh:
            temp_rh = h
    total_needed_h = temp_y + temp_rh + margin
    
    # Use power-of-two height
    atlas_h = 2048
    if total_needed_h > 2048:
        atlas_h = 4096
    elif total_needed_h <= 1024:
        atlas_h = 1024
        
    atlas = np.zeros((atlas_h, atlas_w, 4), dtype=np.uint8)
    
    current_x = margin
    current_y = margin
    row_height = 0
    
    for idx in sorted_indices:
        item = items[idx]
        w, h = item['w'], item['h']
        if current_x + w + margin > atlas_w:
            current_x = margin
            current_y += row_height + margin
            row_height = 0
            
        # Place sprite at (current_x, current_y)
        atlas[current_y:current_y+h, current_x:current_x+w] = item['rgba']
        
        placements.append({
            'name': item['name'],
            'x': current_x,
            'y': current_y,
            'w': w,
            'h': h,
            'idx': idx
        })
        
        current_x += w + margin
        if h > row_height:
            row_height = h
            
    return atlas, placements, atlas_w, atlas_h

def write_unity_meta(meta_path, guid, placements, atlas_w, atlas_h):
    # Sort placements by name for stable meta file
    placements_sorted = sorted(placements, key=lambda p: p['name'])
    
    meta_lines = []
    meta_lines.append("fileFormatVersion: 2")
    meta_lines.append(f"guid: {guid}")
    meta_lines.append("TextureImporter:")
    meta_lines.append("  internalIDToNameTable:")
    for p in placements_sorted:
        int_id, _ = generate_unity_id(p['name'])
        meta_lines.append("  - first:")
        meta_lines.append(f"      213: {int_id}")
        meta_lines.append(f"    second: {p['name']}")
    meta_lines.append("  externalObjects: {}")
    meta_lines.append("  serializedVersion: 13")
    meta_lines.append("  mipmaps:")
    meta_lines.append("    mipMapMode: 0")
    meta_lines.append("    enableMipMap: 0")
    meta_lines.append("    sRGBTexture: 1")
    meta_lines.append("    linearTexture: 0")
    meta_lines.append("    fadeOut: 0")
    meta_lines.append("    borderMipMap: 0")
    meta_lines.append("    mipMapsPreserveCoverage: 0")
    meta_lines.append("    alphaTestReferenceValue: 0.5")
    meta_lines.append("    mipMapFadeDistanceStart: 1")
    meta_lines.append("    mipMapFadeDistanceEnd: 3")
    meta_lines.append("  bumpmap:")
    meta_lines.append("    convertToNormalMap: 0")
    meta_lines.append("    externalNormalMap: 0")
    meta_lines.append("    heightScale: 0.25")
    meta_lines.append("    normalMapFilter: 0")
    meta_lines.append("    flipGreenChannel: 0")
    meta_lines.append("  isReadable: 0")
    meta_lines.append("  streamingMipmaps: 0")
    meta_lines.append("  streamingMipmapsPriority: 0")
    meta_lines.append("  vTOnly: 0")
    meta_lines.append("  ignoreMipmapLimit: 0")
    meta_lines.append("  grayScaleToAlpha: 0")
    meta_lines.append("  generateCubemap: 6")
    meta_lines.append("  cubemapConvolution: 0")
    meta_lines.append("  seamlessCubemap: 0")
    meta_lines.append("  textureFormat: 1")
    meta_lines.append("  maxTextureSize: 8192")
    meta_lines.append("  textureSettings:")
    meta_lines.append("    serializedVersion: 2")
    meta_lines.append("    filterMode: 1") # Bilinear
    meta_lines.append("    aniso: 1")
    meta_lines.append("    mipBias: 0")
    meta_lines.append("    wrapU: 1")
    meta_lines.append("    wrapV: 1")
    meta_lines.append("    wrapW: 1")
    meta_lines.append("  nPOTScale: 0")
    meta_lines.append("  lightmap: 0")
    meta_lines.append("  compressionQuality: 100")
    meta_lines.append("  spriteMode: 2") # Multiple
    meta_lines.append("  spriteExtrude: 1")
    meta_lines.append("  spriteMeshType: 1")
    meta_lines.append("  alignment: 0")
    meta_lines.append("  spritePivot: {x: 0.5, y: 0.5}")
    meta_lines.append("  spritePixelsToUnits: 100")
    meta_lines.append("  spriteBorder: {x: 0, y: 0, z: 0, w: 0}")
    meta_lines.append("  spriteGenerateFallbackPhysicsShape: 1")
    meta_lines.append("  alphaUsage: 1")
    meta_lines.append("  alphaIsTransparency: 1")
    meta_lines.append("  spriteTessellationMethod: 0")
    meta_lines.append("  spriteTessellationDetail: -1")
    meta_lines.append("  spriteGeometrySubdivision: -1")
    meta_lines.append("  textureType: 8")
    meta_lines.append("  textureShape: 1")
    meta_lines.append("  singleChannelComponent: 0")
    meta_lines.append("  flipbookRows: 1")
    meta_lines.append("  flipbookColumns: 1")
    meta_lines.append("  maxTextureSizeSet: 0")
    meta_lines.append("  compressionQualitySet: 0")
    meta_lines.append("  textureFormatSet: 0")
    meta_lines.append("  ignorePngGamma: 0")
    meta_lines.append("  applyGammaDecoding: 0")
    meta_lines.append("  swizzle: 50462976")
    meta_lines.append("  cookieLightType: 0")
    meta_lines.append("  platformSettings:")
    meta_lines.append("  - serializedVersion: 4")
    meta_lines.append("    buildTarget: DefaultTexturePlatform")
    meta_lines.append("    maxTextureSize: 8192")
    meta_lines.append("    resizeAlgorithm: 0")
    meta_lines.append("    textureFormat: -1")
    meta_lines.append("    textureCompression: 0") # Uncompressed
    meta_lines.append("    compressionQuality: 100")
    meta_lines.append("    crunchedCompression: 0")
    meta_lines.append("    allowsAlphaSplitting: 0")
    meta_lines.append("    overridden: 0")
    meta_lines.append("    ignorePlatformSupport: 0")
    meta_lines.append("    androidETC2FallbackOverride: 0")
    meta_lines.append("    forceMaximumCompressionQuality_BC6H_BC7: 0")
    meta_lines.append("  - serializedVersion: 4")
    meta_lines.append("    buildTarget: Standalone")
    meta_lines.append("    maxTextureSize: 8192")
    meta_lines.append("    resizeAlgorithm: 0")
    meta_lines.append("    textureFormat: -1")
    meta_lines.append("    textureCompression: 0") # Uncompressed
    meta_lines.append("    compressionQuality: 100")
    meta_lines.append("    crunchedCompression: 0")
    meta_lines.append("    allowsAlphaSplitting: 0")
    meta_lines.append("    overridden: 0")
    meta_lines.append("    ignorePlatformSupport: 0")
    meta_lines.append("    androidETC2FallbackOverride: 0")
    meta_lines.append("    forceMaximumCompressionQuality_BC6H_BC7: 0")
    meta_lines.append("  spriteSheet:")
    meta_lines.append("    serializedVersion: 2")
    meta_lines.append("    sprites:")

    for p in placements_sorted:
        int_id, sprite_id = generate_unity_id(p['name'])
        # Unity coordinates: (0,0) is bottom-left
        unity_x = p['x']
        unity_y = atlas_h - p['y'] - p['h']
        unity_w = p['w']
        unity_h = p['h']
        
        meta_lines.append("    - serializedVersion: 2")
        meta_lines.append(f"      name: {p['name']}")
        meta_lines.append("      rect:")
        meta_lines.append("        serializedVersion: 2")
        meta_lines.append(f"        x: {unity_x}")
        meta_lines.append(f"        y: {unity_y}")
        meta_lines.append(f"        width: {unity_w}")
        meta_lines.append(f"        height: {unity_h}")
        meta_lines.append("      alignment: 0")
        meta_lines.append("      pivot: {x: 0.5, y: 0.5}")
        meta_lines.append("      border: {x: 0, y: 0, z: 0, w: 0}")
        meta_lines.append("      customData: ")
        meta_lines.append("      outline: []")
        meta_lines.append("      physicsShape: []")
        meta_lines.append("      tessellationDetail: -1")
        meta_lines.append("      bones: []")
        meta_lines.append(f"      spriteID: {sprite_id}")
        meta_lines.append(f"      internalID: {int_id}")
        meta_lines.append("      vertices: []")
        meta_lines.append("      indices: ")
        meta_lines.append("      edges: []")
        meta_lines.append("      weights: []")
        
    meta_lines.append("  spritePackingTag: ")
    meta_lines.append("  pVRTCImageData: ")
    meta_lines.append("  userData: ")
    meta_lines.append("  assetBundleName: ")
    meta_lines.append("  assetBundleVariant: ")
    
    with open(meta_path, 'w', encoding='utf-8') as f:
        f.write('\n'.join(meta_lines) + '\n')
    print(f"Wrote metadata with {len(placements)} sprites to {meta_path}")

def run():
    print("=== Extracting and packing Dark-Back1 ===")
    items1 = extract_dark_back1()
    print(f"Extracted {len(items1)} items for Dark-Back1")
    
    # Save individual PNGs
    os.makedirs('Assets/Sprites/TileSets/Individual/Dark-Back1', exist_ok=True)
    for it in items1:
        img = Image.fromarray(it['rgba'])
        img.save(f"Assets/Sprites/TileSets/Individual/Dark-Back1/{it['name']}.png")
        
    atlas1, place1, w1, h1 = pack_sprites_atlas(items1, 2048, margin=10)
    Image.fromarray(atlas1).save('Assets/Sprites/TileSets/Dark-Back1.png')
    print(f"Saved Dark-Back1.png ({w1}x{h1})")
    
    # Existing GUID for Dark-Back1
    guid1 = "d7e9fe636db362a4b8a3d5a8298df035"
    write_unity_meta('Assets/Sprites/TileSets/Dark-Back1.png.meta', guid1, place1, w1, h1)
    
    print("\n=== Extracting and packing Dark-Back2 ===")
    items2 = extract_dark_back2()
    print(f"Extracted {len(items2)} items for Dark-Back2")
    
    # Save individual PNGs
    os.makedirs('Assets/Sprites/TileSets/Individual/Dark-Back2', exist_ok=True)
    for it in items2:
        img = Image.fromarray(it['rgba'])
        img.save(f"Assets/Sprites/TileSets/Individual/Dark-Back2/{it['name']}.png")
        
    atlas2, place2, w2, h2 = pack_sprites_atlas(items2, 2048, margin=10)
    Image.fromarray(atlas2).save('Assets/Sprites/TileSets/Dark-Back2.png')
    print(f"Saved Dark-Back2.png ({w2}x{h2})")
    
    # Existing GUID for Dark-Back2
    guid2 = "245bc2017fcff4047a89fe069663b69e"
    write_unity_meta('Assets/Sprites/TileSets/Dark-Back2.png.meta', guid2, place2, w2, h2)
    
    print("\n=== All tilesets successfully processed! ===")

if __name__ == '__main__':
    run()
