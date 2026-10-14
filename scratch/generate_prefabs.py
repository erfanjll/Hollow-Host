import os
import re
import uuid
import hashlib

def generate_unity_id(name_str):
    h = hashlib.md5(name_str.encode('utf-8')).hexdigest()
    int_id = int(h[:16], 16)
    if int_id >= 2**63:
        int_id -= 2**64
    sprite_id = h
    return int_id, sprite_id

def generate_guid(name_str):
    return hashlib.md5((name_str + "_prefab_guid").encode('utf-8')).hexdigest()

def ensure_folder(path):
    os.makedirs(path, exist_ok=True)
    meta_path = path.rstrip('/\\') + '.meta'
    if not os.path.exists(meta_path):
        folder_guid = hashlib.md5(path.encode('utf-8')).hexdigest()
        with open(meta_path, 'w', encoding='utf-8') as f:
            f.write(f"fileFormatVersion: 2\nguid: {folder_guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")

def make_prefab_yaml(name, internal_id, texture_guid, width=1.0, height=1.0):
    content = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &100000
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: 100001}}
  - component: {{fileID: 100002}}
  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &100001
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 100000}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!212 &100002
SpriteRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 100000}}
  m_Enabled: 1
  m_CastShadows: 0
  m_ReceiveShadows: 0
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RayTracingMode: 0
  m_RayTraceProcedural: 0
  m_RayTracingAccelStructBuildFlagsOverride: 0
  m_RayTracingAccelStructBuildFlags: 1
  m_SmallMeshCulling: 1
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
  - {{fileID: 10754, guid: 0000000000000000f000000000000000, type: 0}}
  m_StaticBatchInfo:
    firstSubMesh: 0
    subMeshCount: 0
  m_StaticBatchRoot: {{fileID: 0}}
  m_ProbeAnchor: {{fileID: 0}}
  m_LightProbeVolumeOverride: {{fileID: 0}}
  m_ScaleInLightmap: 1
  m_ReceiveGI: 1
  m_PreserveUVs: 0
  m_IgnoreNormalsForChartDetection: 0
  m_ImportantGI: 0
  m_StitchLightmapSeams: 1
  m_SelectedEditorRenderState: 0
  m_MinimumChartSize: 4
  m_AutoUVMaxDistance: 0.5
  m_AutoUVMaxAngle: 89
  m_LightmapParameters: {{fileID: 0}}
  m_SortingLayerID: 0
  m_SortingLayer: 0
  m_SortingOrder: 0
  m_Sprite: {{fileID: {internal_id}, guid: {texture_guid}, type: 3}}
  m_Color: {{r: 1, g: 1, b: 1, a: 1}}
  m_FlipX: 0
  m_FlipY: 0
  m_DrawMode: 0
  m_Size: {{x: {width:.4f}, y: {height:.4f}}}
  m_AdaptiveModeThreshold: 0.5
  m_SpriteTileMode: 0
  m_WasSpriteAssigned: 1
  m_MaskInteraction: 0
  m_SpriteSortPoint: 0
"""
    return content

def make_prefab_meta(guid):
    return f"""fileFormatVersion: 2
guid: {guid}
PrefabImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

def generate_prefabs_for_meta(meta_path, texture_guid, target_dir):
    ensure_folder(target_dir)
    with open(meta_path, 'r', encoding='utf-8') as f:
        text = f.read()
    
    # match sprite entries
    pattern = r'name:\s*([^\n]+)\s+rect:\s+serializedVersion: 2\s+x:\s*([0-9.]+)\s+y:\s*([0-9.]+)\s+width:\s*([0-9.]+)\s+height:\s*([0-9.]+)'
    matches = re.findall(pattern, text)
    print(f"Generating {len(matches)} prefabs in {target_dir}...")
    
    for m in matches:
        name = m[0].strip()
        w = float(m[3]) / 100.0
        h = float(m[4]) / 100.0
        int_id, _ = generate_unity_id(name)
        prefab_guid = generate_guid(name)
        
        prefab_yaml = make_prefab_yaml(name, int_id, texture_guid, w, h)
        meta_yaml = make_prefab_meta(prefab_guid)
        
        prefab_path = os.path.join(target_dir, f"{name}.prefab")
        prefab_meta_path = prefab_path + ".meta"
        
        with open(prefab_path, 'w', encoding='utf-8') as pf:
            pf.write(prefab_yaml)
            
        with open(prefab_meta_path, 'w', encoding='utf-8') as mf:
            mf.write(meta_yaml)

def run():
    ensure_folder("Assets/Prefabs")
    ensure_folder("Assets/Prefabs/TileSets")
    
    # Dark-Back1
    guid1 = "d7e9fe636db362a4b8a3d5a8298df035"
    generate_prefabs_for_meta("Assets/Sprites/TileSets/Dark-Back1.png.meta", guid1, "Assets/Prefabs/TileSets/Dark-Back1")
    
    # Dark-Back2
    guid2 = "245bc2017fcff4047a89fe069663b69e"
    generate_prefabs_for_meta("Assets/Sprites/TileSets/Dark-Back2.png.meta", guid2, "Assets/Prefabs/TileSets/Dark-Back2")
    
    print("All prefabs successfully generated!")

if __name__ == '__main__':
    run()
