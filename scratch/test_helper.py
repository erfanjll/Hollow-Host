import os
import sys
import uuid
import hashlib
import numpy as np
from PIL import Image
from scipy.ndimage import label, find_objects, binary_opening, binary_dilation

def generate_unity_id(name_str):
    h = hashlib.md5(name_str.encode('utf-8')).hexdigest()
    # 64-bit signed int for internalID
    int_id = int(h[:16], 16)
    if int_id >= 2**63:
        int_id -= 2**64
    # 32-hex chars for spriteID
    sprite_id = h
    return int_id, sprite_id

def extract_clean_subimage(arr, x0, y0, x1, y1, min_px=20):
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
    # dilate slightly to include fine edge details/leaves
    comp_dil = binary_dilation(comp_mask, iterations=3)
    sub[~comp_dil] = 0
    
    # tight crop on alpha > 2
    nz_y, nz_x = np.where(sub[:, :, 3] > 2)
    if len(nz_y) == 0:
        return None
    
    ty0, ty1 = nz_y.min(), nz_y.max() + 1
    tx0, tx1 = nz_x.min(), nz_x.max() + 1
    
    cropped = sub[ty0:ty1, tx0:tx1]
    # add 2px transparent padding around
    padded = np.zeros((cropped.shape[0] + 4, cropped.shape[1] + 4, 4), dtype=np.uint8)
    padded[2:-2, 2:-2] = cropped
    return padded

print("Helper script ready.")
