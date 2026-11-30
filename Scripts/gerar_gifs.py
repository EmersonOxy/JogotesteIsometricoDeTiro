# -*- coding: utf-8 -*-
"""
Gera um GIF animado (em loop) para cada idle do PersonagemBase.
Nao precisa de programas extras: renderiza no Blender e grava o GIF com um codificador proprio.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/gerar_gifs.py
"""
import bpy
import math
import os
import shutil

import numpy as np
from mathutils import Vector

ROOT = r"D:\PersonagemBase"
OUT_DIR = os.path.join(ROOT, "GIFs")
TMP = os.path.join(ROOT, "Blender", "_quadros_gif")
SIZE = 420
STEP = 2                 # renderiza 1 a cada 2 quadros (15 fps)
ANIMS = ["Idle_Padrao", "Idle_OlharLados", "Idle_BalancarPe"]


def log(*a):
    print("[gif]", *a, flush=True)


# ------------------------------------------------------------------ codificador GIF

def lzw_encode(data, mcs=8):
    clear = 1 << mcs
    eoi = clear + 1
    st = {"size": mcs + 1, "nxt": eoi + 1, "buf": 0, "nbits": 0}
    out = bytearray()

    def emit(code):
        st["buf"] |= code << st["nbits"]
        st["nbits"] += st["size"]
        while st["nbits"] >= 8:
            out.append(st["buf"] & 0xFF)
            st["buf"] >>= 8
            st["nbits"] -= 8
        if st["nxt"] >= (1 << st["size"]) and st["size"] < 12:
            st["size"] += 1

    table = {}
    emit(clear)
    it = iter(data)
    prefix = next(it)
    for k in it:
        key = (prefix << 8) | k
        c = table.get(key)
        if c is not None:
            prefix = c
            continue
        emit(prefix)
        if st["nxt"] >= 4095:
            emit(clear)
            table.clear()
            st["nxt"] = eoi + 1
            st["size"] = mcs + 1
        else:
            table[key] = st["nxt"]
            st["nxt"] += 1
        prefix = k
    emit(prefix)
    emit(eoi)
    if st["nbits"] > 0:
        out.append(st["buf"] & 0xFF)
    return bytes(out)


def sub_blocks(b):
    out = bytearray()
    for i in range(0, len(b), 255):
        chunk = b[i:i + 255]
        out.append(len(chunk))
        out += chunk
    out.append(0)
    return bytes(out)


def build_palette(frames):
    allpx = np.concatenate([f.reshape(-1, 3) for f in frames[::3]])
    keys = (allpx[:, 0].astype(np.int64) << 16) | (allpx[:, 1].astype(np.int64) << 8) | allpx[:, 2]
    uniq, counts = np.unique(keys, return_counts=True)
    top = uniq[np.argsort(-counts)[:256]]
    pal = np.stack([(top >> 16) & 255, (top >> 8) & 255, top & 255], 1).astype(np.int32)
    if len(pal) < 256:
        pal = np.concatenate([pal, np.zeros((256 - len(pal), 3), np.int32)])
    return pal


def map_to_palette(frame, pal):
    px = frame.reshape(-1, 3).astype(np.int32)
    keys = (px[:, 0] << 16) | (px[:, 1] << 8) | px[:, 2]
    uniq, inv = np.unique(keys, return_inverse=True)
    uc = np.stack([(uniq >> 16) & 255, (uniq >> 8) & 255, uniq & 255], 1)
    idx = np.empty(len(uniq), np.int32)
    for i in range(0, len(uniq), 2048):
        d = ((uc[i:i + 2048, None, :] - pal[None, :, :]) ** 2).sum(-1)
        idx[i:i + 2048] = d.argmin(1)
    return idx[inv].reshape(frame.shape[:2]).astype(np.uint8)


def write_gif(path, frames, fps):
    h, w = frames[0].shape[:2]
    pal = build_palette(frames)
    idx_frames = [map_to_palette(f, pal) for f in frames]
    out = bytearray(b"GIF89a")
    out += w.to_bytes(2, "little") + h.to_bytes(2, "little") + bytes([0xF7, 0, 0])
    out += pal.astype(np.uint8).tobytes()
    out += b"\x21\xFF\x0BNETSCAPE2.0\x03\x01\x00\x00\x00"          # loop infinito
    acc = 0.0
    prev = None
    for fi, cur in enumerate(idx_frames):
        acc += 100.0 / fps
        delay = int(round(acc))
        acc -= delay
        if prev is None:
            x0, y0, x1, y1 = 0, 0, w, h
        else:
            diff = np.argwhere(cur != prev)
            if len(diff) == 0:
                x0, y0, x1, y1 = 0, 0, 1, 1
            else:
                (y0, x0), (y1, x1) = diff.min(0), diff.max(0) + 1
        sub = cur[y0:y1, x0:x1]
        out += b"\x21\xF9\x04\x04" + delay.to_bytes(2, "little") + b"\x00\x00"
        out += b"\x2C" + int(x0).to_bytes(2, "little") + int(y0).to_bytes(2, "little")
        out += int(x1 - x0).to_bytes(2, "little") + int(y1 - y0).to_bytes(2, "little") + b"\x00"
        out += b"\x08" + sub_blocks(lzw_encode(sub.ravel().tolist()))
        prev = cur
    out += b"\x3B"
    with open(path, "wb") as fh:
        fh.write(out)
    log("GIF salvo: %s (%d quadros, %.0f KB)" % (path, len(frames), len(out) / 1024))


# ------------------------------------------------------------------ render

def setup_scene():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.resolution_x = sc.render.resolution_y = SIZE
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    try:
        sc.render.image_settings.media_type = 'IMAGE'
    except Exception:
        pass
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGB'
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'MATERIAL'
    sh.show_object_outline = True
    sh.object_outline_color = (0.12, 0.10, 0.09)
    sh.show_shadows = True
    sh.shadow_intensity = 0.35
    if sc.world is None:
        sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.30, 0.33, 0.38)
    # chao
    bpy.ops.mesh.primitive_plane_add(size=20.0, location=(0, 0, 0))
    floor = bpy.context.active_object
    mat = bpy.data.materials.new("Chao")
    mat.diffuse_color = (0.55, 0.57, 0.60, 1)
    floor.data.materials.append(mat)
    # camera 3/4 de cima (parecida com a vista do jogo, mas proxima)
    cam = bpy.data.objects.new("GifCam", bpy.data.cameras.new("GifCam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.lens = 62
    target = Vector((0, 0, 0.86))
    cam.location = Vector((1.75, -3.0, 2.05))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    return sc


def make_stripes(n=24):
    """Listras no chao que se movem para tras: mostram a velocidade e se o pe escorrega."""
    mat = bpy.data.materials.new("Listra")
    mat.diffuse_color = (0.42, 0.44, 0.47, 1)
    out = []
    for i in range(n):
        bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0, 0, 0.001))
        o = bpy.context.active_object
        o.scale = (10.0, 0.035, 1.0)
        o.data.materials.append(mat)
        out.append(o)
    return out


def place_stripes(stripes, offset, spacing):
    if spacing <= 0:                 # sem listras (idles)
        for o in stripes:
            o.hide_render = True
        return
    span = spacing * len(stripes)
    for i, o in enumerate(stripes):
        o.location.y = ((i * spacing + offset) % span) - span / 2
        o.hide_render = spacing <= 0


def render_sequence(sc, arm, name, segments, stripes, spacing, step=STEP):
    """segments: [(action, repeticoes)]. O chao acumula o deslocamento entre os segmentos."""
    frames = []
    os.makedirs(TMP, exist_ok=True)
    base = 0.0
    n = 0
    for act_name, reps in segments:
        act = bpy.data.actions[act_name]
        arm.animation_data.action = act
        f0, f1 = int(act.frame_start), int(act.frame_end)
        for r in range(reps):
            for f in range(f0, f1, step):
                sc.frame_set(f)
                place_stripes(stripes, base + float(arm.get("chao", 0.0)), spacing)
                p = os.path.join(TMP, "%s_%05d.png" % (name, n))
                n += 1
                sc.render.filepath = p
                bpy.ops.render.render(write_still=True)
                im = bpy.data.images.load(p)
                px = np.array(im.pixels[:], np.float32).reshape(SIZE, SIZE, -1)[::-1, :, :3]
                frames.append(np.clip(px * 255 + 0.5, 0, 255).astype(np.uint8))
                bpy.data.images.remove(im)
            sc.frame_set(f1)
            base += float(arm.get("chao", 0.0))
    return frames


# nome do GIF -> (segmentos, espacamento das listras; 0 = sem listras)
GIFS = {
    "Idle_Padrao": ([("Idle_Padrao", 1)], 0),
    "Idle_OlharLados": ([("Idle_OlharLados", 1)], 0),
    "Idle_BalancarPe": ([("Idle_BalancarPe", 1)], 0),
    "Andar": ([("Andar", 2)], 0.5),
    "Correr": ([("Correr", 3)], 0.6),
    "Andar_Inicio_e_Parar": ([("Andar_Inicio", 1), ("Andar", 2), ("Andar_Parar", 1)], 0.5),
    "Correr_Inicio_e_Parar": ([("Correr_Inicio", 1), ("Correr", 3), ("Correr_Parar", 1)], 0.6),
    "Ataque_Soco": ([("Ataque_Soco", 1)], 0),
    "Ataque_Chute": ([("Ataque_Chute", 1)], 0),
    "Ataques_Alternados": ([("Ataque_Soco", 1), ("Ataque_Chute", 1), ("Ataque_Soco", 1), ("Ataque_Chute", 1)], 0),
    "Dano_Fraco": ([("Dano_Fraco", 1)], 0),
    "Dano_Forte": ([("Dano_Forte", 1)], 0),
    "Ataque_Cruzado": ([("Ataque_Cruzado", 1)], 0),
    "Ataque_Chute_Lateral": ([("Ataque_Chute_Lateral", 1)], 0),
    "Ataques_Aleatorios": ([("Ataque_Soco", 1), ("Ataque_Chute_Lateral", 1), ("Ataque_Cruzado", 1), ("Ataque_Chute", 1),
                            ("Ataque_Cruzado", 1), ("Ataque_Soco", 1)], 0),
    "Virar_Tronco": ([("Virar_Demo", 1)], 0),
    "Morte": ([("Morte", 1)], 0),
    "Morte_Para_Nascimento": ([("Morte_Para_Nascimento", 1)], 0),
    "Nascimento": ([("Nascimento", 1)], 0),
    "Morte_Transicao_Nascimento": ([("Morte", 1), ("Morte_Para_Nascimento", 1), ("Nascimento", 1)], 0),
    # inimigo zumbi (mesmo corpo, pintado de verde)
    "Zumbi_Andar": ([("Zumbi_Andar", 3)], 0.35),
    "Zumbi_Ataque": ([("Zumbi_Ataque", 2)], 0),
    "Zumbi_Morte": ([("Zumbi_Morte", 1)], 0),
}
VERDE_ZUMBI = (0.36, 0.55, 0.30, 1)

# camera mais alta e afastada para ver o personagem no chao
CAM_CHAO = {"Morte", "Morte_Para_Nascimento", "Nascimento", "Morte_Transicao_Nascimento", "Zumbi_Morte"}

# animacoes rapidas: 30 quadros por segundo e uma pausa parado antes
RAPIDOS = {"Ataque_Soco", "Ataque_Chute", "Ataques_Alternados", "Dano_Fraco", "Dano_Forte",
           "Ataque_Cruzado", "Ataque_Chute_Lateral", "Ataques_Aleatorios", "Zumbi_Ataque"}

# camera mais de lado (lado direito do personagem) para ver bem o soco e o chute
CAM_LADO = {"Ataque_Soco", "Ataque_Chute", "Ataques_Alternados", "Dano_Fraco", "Dano_Forte",
            "Ataque_Cruzado", "Ataque_Chute_Lateral", "Ataques_Aleatorios", "Zumbi_Ataque"}


def main():
    import sys
    os.makedirs(OUT_DIR, exist_ok=True)
    sc = setup_scene()
    arm = bpy.data.objects["Armature"]
    stripes = make_stripes()
    fps = sc.render.fps / STEP
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, (segments, spacing) in GIFS.items():
        if only and name not in only:
            continue
        segs = [(a, r) for a, r in segments if r > 0 and a in bpy.data.actions]
        pele = bpy.data.materials.get("M_Pele")
        cor_pele = tuple(pele.diffuse_color) if pele else None
        if pele and name.startswith("Zumbi"):
            pele.diffuse_color = VERDE_ZUMBI          # so no GIF: o arquivo .blend nao e salvo
        cam = sc.camera
        pos_original = cam.location.copy()
        rot_original = cam.rotation_euler.copy()
        if name in CAM_LADO:
            cam.location = Vector((-3.1, -1.9, 1.7))
            cam.rotation_euler = (Vector((0, -0.2, 0.95)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        if name in CAM_CHAO:
            cam.location = Vector((-3.4, -2.6, 2.4))
            alvo = Vector((0, -0.5, 0.45)) if name.startswith("Zumbi") else Vector((0, -0.15, 0.55))
            cam.rotation_euler = (alvo - cam.location).to_track_quat('-Z', 'Y').to_euler()
        passo = 1 if name in RAPIDOS else STEP          # ataques sao rapidos: 30 quadros por segundo
        frames = render_sequence(sc, arm, name, segs, stripes, spacing, passo)
        cam.location, cam.rotation_euler = pos_original, rot_original
        if pele:
            pele.diffuse_color = cor_pele
        if name in RAPIDOS:
            frames = [frames[0]] * 12 + frames
        if name in CAM_CHAO:
            frames = [frames[0]] * 8 + frames + [frames[-1]] * 12      # pausa no inicio e no fim                     # pausa parado antes de atacar
        if name.endswith("_e_Parar"):
            frames = [frames[0]] * 8 + frames + [frames[-1]] * 10    # pausa parado no inicio e no fim
        write_gif(os.path.join(OUT_DIR, name + ".gif"), frames, sc.render.fps / passo)
    shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
