# -*- coding: utf-8 -*-
"""
Mede quanto o rifle (preso na mao esquerda) entra no corpo do personagem, quadro a quadro:
para cada vertice do rifle, acha o ponto mais perto da malha do corpo (sem as maos) e ve se esta por dentro.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/medir_rifle_corpo.py -- Acao1 Acao2 ...
"""
import bpy
import os
import sys

from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import previa_rifle_anims as PR

PARTES = ["Corpo_Torso", "Corpo_Quadril", "Corpo_Cabeca", "Corpo_Bracos", "Corpo_Antebracos", "Corpo_Coxas"]


def medir(arm, rif, acao, passo=2):
    PR.usar_acao(arm, acao)
    act = bpy.data.actions[acao]
    pecas_rifle = [o for o in rif.children if o.type == 'MESH' and o.name in ("Rifle_Raiz", "Rifle_Ferrolho")]
    pior = {}
    for f in range(int(act.frame_start), int(act.frame_end) + 1, passo):
        bpy.context.scene.frame_set(f)
        dg = bpy.context.evaluated_depsgraph_get()
        pts = []
        for o in pecas_rifle:
            ev = o.evaluated_get(dg)
            M = o.matrix_world
            pts += [M @ v.co for v in ev.data.vertices]
        for nome in PARTES:
            o = bpy.data.objects.get(nome)
            if not o:
                continue
            bvh = BVHTree.FromObject(o, dg)
            for p in pts:
                loc, nrm, _, dist = bvh.find_nearest(p, 0.2)
                if loc is None:
                    continue
                d = (p - loc).dot(nrm)
                if d < 0 and -d > pior.get(nome, (0, 0))[0]:
                    pior[nome] = (-d, f)
    partes = ", ".join("%s %.1f cm (q%d)" % (n.replace("Corpo_", ""), v[0] * 100, v[1]) for n, v in sorted(pior.items(), key=lambda kv: -kv[1][0]))
    print("DENTRO %-18s %s" % (acao, partes or "nada entra no corpo"), flush=True)


def main():
    arm = bpy.data.objects["Armature"]
    rel = PR.rifle_na_mao_esquerda(arm)
    rif = PR.anexar(arm, rel)
    PR.usar_acao(rif, "Rifle_Pronto")
    acoes = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["Rifle_Mirar", "Rifle_Atirar", "Rifle_Recarregar"]
    for a in acoes:
        if a in bpy.data.actions:
            medir(arm, rif, a)


main()
