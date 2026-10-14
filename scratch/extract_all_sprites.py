import os
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import label, find_objects, binary_opening, binary_dilation

def extract_dark_back1():
    img_path = 'Assets/Sprites/TileSets/Dark-Back1.png'
    im = Image.open(img_path)
    arr = np.array(im)
    
    # Clean stray marks:
    # 1. crop mark at (260..285, 575..595)
    arr[575:595, 260:285, 3] = 0
    # 2. horizontal mark at (690..755, 382..392)
    arr[382:392, 690:755, 3] = 0
    # 3. vertical mark at (1020..1040, 420..585)
    arr[420:585, 1020:1040, 3] = 0
    # 4. vertical line at (1030..1040, 810..1005)
    arr[810:1005, 1030:1040, 3] = 0
    
    alpha = arr[:, :, 3]
    
    elements = []
    
    # Definition of regions and their components in Dark-Back1
    # Row 0: y in [35, 175] -> 6 objects
    # 1. Long ground platform: x: 15..760
    # 2. Floating stalactite island 1: x: 775..970
    # 3. Floating stalactite island 2: x: 975..1115
    # 4. Hanging stalactite 3: x: 1120..1270
    # 5. Hanging spike 4: x: 1275..1365
    # 6. Hanging rock 5: x: 1370..1520
    row0_boxes = [
        ("Ground_Long_01", 15, 35, 760, 175),
        ("Island_Stalactite_01", 775, 45, 970, 175),
        ("Island_Stalactite_02", 975, 45, 1115, 175),
        ("Hanging_Stalactite_01", 1120, 45, 1270, 190),
        ("Hanging_Spike_01", 1275, 45, 1365, 195),
        ("Hanging_Rock_01", 1370, 45, 1520, 175),
    ]
    
    # Row 1: y in [170, 395] -> 9 objects
    # 7. Hanging platform large: x: 15..470, y: 170..370
    # 8. Small island top-left: x: 485..620, y: 185..265
    # 9. Small island top-right: x: 630..755, y: 185..275
    # 10. Medium island bottom-left: x: 490..700, y: 275..380
    # 11. Medium island bottom-right: x: 705..920, y: 270..390
    # 12. Floating rock small (top of column): x: 780..920, y: 185..275
    # 13. Column / small ledge: x: 935..1035, y: 185..250
    # 14. Column / pillar block: x: 935..1035, y: 250..380
    # 15. Floating rock platform: x: 1040..1220, y: 185..305
    # 16. Giant diagonal ramp: x: 1045..1520, y: 150..375
    row1_boxes = [
        ("Platform_Hanging_Large", 15, 170, 470, 370),
        ("Island_Small_01", 485, 185, 620, 265),
        ("Island_Small_02", 630, 185, 755, 275),
        ("Island_Medium_01", 490, 275, 700, 380),
        ("Island_Medium_02", 705, 270, 920, 390),
        ("Island_Small_03", 780, 185, 920, 275),
        ("Ledge_Column_Top", 935, 185, 1035, 250),
        ("Pillar_Column_Block", 935, 250, 1035, 380),
        ("Platform_Floating_Rock", 1040, 185, 1220, 305),
        ("Ground_Ramp_Slope_Giant", 1045, 150, 1520, 375),
    ]
    
    # Row 2: y in [400, 585] -> 7 objects
    # 17. Suspension bridge: x: 20..340
    # 18. Archway gate: x: 345..615
    # 19. Small bridge: x: 620..800
    # 20. Double arch: x: 810..1020
    # 21. Staircase short: x: 1050..1180, y: 420..540
    # 22. Staircase long: x: 1140..1375, y: 430..585
    # 23. Staircase medium: x: 1320..1485, y: 440..585
    row2_boxes = [
        ("Bridge_Rope_01", 20, 410, 340, 575),
        ("Gate_Arch_Banner_01", 345, 405, 615, 575),
        ("Bridge_Small_01", 620, 440, 800, 555),
        ("Gate_Double_Arch_01", 810, 405, 1020, 585),
        ("Stairs_Short_01", 1050, 420, 1180, 540),
        ("Stairs_Long_01", 1140, 430, 1375, 585),
        ("Stairs_Medium_01", 1320, 440, 1485, 585),
    ]
    
    # Row 3: y in [590, 785] -> 10 objects
    # 24. Half arch pillar: x: 40..140
    # 25. Spiked trap platform: x: 165..335
    # 26. Brazier altar: x: 350..470
    # 27. Suspended wooden chain platform: x: 490..640
    # 28. Floating rock with bush: x: 650..770
    # 29. Pillar with banner: x: 765..865
    # 30. Stalactite platform with sharp spikes: x: 875..1035
    # 31. Floating rock 1: x: 1050..1160
    # 32. Floating rock 2: x: 1165..1260
    # 33. Spike trap block with red spikes: x: 1370..1485
    row3_boxes = [
        ("Pillar_Banner_HalfArch", 40, 605, 140, 780),
        ("Trap_Platform_Spikes", 165, 645, 335, 775),
        ("Altar_Brazier_Torch", 350, 615, 470, 775),
        ("Platform_Hanging_Chains", 490, 595, 640, 775),
        ("Island_Bush_Rock", 650, 640, 770, 775),
        ("Pillar_Banner_Stand", 765, 615, 865, 780),
        ("Platform_Spike_Stalactite", 875, 615, 1035, 775),
        ("Island_Small_Float_01", 1050, 635, 1160, 755),
        ("Island_Small_Float_02", 1165, 680, 1260, 765),
        ("Trap_Spike_Block", 1370, 625, 1485, 775),
    ]
    
    # Row 4 (Left side: 10 architectural props)
    row4_left_boxes = [
        ("Prop_Ruined_Pillar", 25, 810, 85, 995),
        ("Prop_Ruined_Arch", 90, 810, 220, 995),
        ("Prop_Twisted_Dead_Tree", 220, 810, 410, 995),
        ("Prop_Banner_Pole_Tall_01", 420, 800, 470, 995),
        ("Prop_Banner_Pole_Tall_02", 480, 805, 550, 995),
        ("Prop_Brazier_FireStand", 560, 850, 635, 995),
        ("Prop_Tombstone_Grave", 640, 865, 725, 995),
        ("Prop_Ruined_Stone_Pile", 720, 865, 845, 995),
        ("Prop_Hanging_Lantern", 850, 840, 935, 995),
        ("Prop_Banner_Stand_Cloth", 935, 830, 1015, 995),
    ]
    
    # Row 4 (Right side: 22 bushes & rocks)
    # Sub-row A (Bushes): y in [820, 890]
    # Sub-row B (Props/Rocks/Skull): y in [890, 945]
    # Sub-row C (Rock clusters): y in [940, 990]
    row4_right_boxes = [
        # Bushes top row
        ("Foliage_Bush_Prickly_Large", 1050, 825, 1120, 890),
        ("Foliage_Bush_Prickly_Medium", 1180, 820, 1255, 890),
        ("Foliage_Bush_Thorny_Big", 1260, 830, 1325, 890),
        ("Foliage_Bush_Fan_Dense", 1360, 835, 1415, 890),
        ("Foliage_Bush_Tiny_01", 1325, 850, 1365, 885),
        ("Foliage_Bush_Round_Small", 1415, 835, 1515, 890),
        ("Foliage_Bush_Tall_Spiky", 1110, 830, 1175, 940),
        
        # Middle row props & rocks
        ("Rock_Chunk_01", 1055, 900, 1110, 940),
        ("Foliage_Bush_Pointed_01", 1165, 890, 1225, 945),
        ("Foliage_Bush_Small_02", 1220, 900, 1275, 945),
        ("Rock_Boulder_Round", 1275, 890, 1335, 945),
        ("Rock_Cube_Solid", 1330, 890, 1435, 948),
        ("Prop_Skull_Pebbles", 1440, 895, 1515, 948),
        
        # Bottom row rocks
        ("Rock_Cluster_Large_01", 1055, 935, 1140, 992),
        ("Rock_Cluster_Ridge_Wide", 1145, 945, 1245, 988),
        ("Rock_Cluster_Medium_02", 1250, 950, 1308, 985),
        ("Rock_Pebble_Small_01", 1312, 950, 1345, 980),
        ("Rock_Mound_Small_02", 1355, 955, 1400, 982),
        ("Rock_Pebble_Smooth_03", 1415, 945, 1460, 982),
        ("Rock_Mound_Tiny_04", 1455, 960, 1495, 985),
    ]
    
    all_defs = [
        ("Row0", row0_boxes),
        ("Row1", row1_boxes),
        ("Row2", row2_boxes),
        ("Row3", row3_boxes),
        ("Row4_Props", row4_left_boxes),
        ("Row4_Foliage", row4_right_boxes),
    ]
    
    extracted = []
    
    for cat_name, boxes in all_defs:
        for name, x0, y0, x1, y1 in boxes:
            # crop region
            sub_arr = arr[y0:y1, x0:x1].copy()
            sub_alpha = sub_arr[:, :, 3]
            
            # find connected components in this local box
            mask = sub_alpha > 15
            lab, num = label(mask)
            if num == 0:
                print(f"Warning: no pixels in box {name} ({x0},{y0},{x1},{y1})")
                continue
            
            # find largest component in this box
            slices = find_objects(lab)
            sizes = [np.count_nonzero(lab == (i+1)) for i in range(num)]
            max_idx = np.argmax(sizes) + 1
            
            # For some objects (like ramp or hanging platform), there may be small satellite leaves/rubble within 5px
            comp_mask = (lab == max_idx)
            # dilate slightly to absorb small leaves
            comp_dil = binary_dilation(comp_mask, iterations=3)
            # keep where dilated or alpha > 25
            sub_arr[~comp_dil] = 0
            
            # tight crop
            nz_y, nz_x = np.where(sub_arr[:, :, 3] > 2)
            if len(nz_y) == 0:
                print(f"Warning: all transparent in {name}")
                continue
                
            ty0, ty1 = nz_y.min(), nz_y.max() + 1
            tx0, tx1 = nz_x.min(), nz_x.max() + 1
            
            final_rgba = sub_arr[ty0:ty1, tx0:tx1]
            
            extracted.append({
                'name': f"DarkBack1_{name}",
                'category': cat_name,
                'rgba': final_rgba,
                'w': tx1 - tx0,
                'h': ty1 - ty0
            })
            
    print(f"Successfully extracted {len(extracted)} sprites for Dark-Back1")
    return extracted

e1 = extract_dark_back1()
