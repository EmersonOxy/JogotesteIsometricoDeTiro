using System;
using UnityEditor;
using UnityEngine;

namespace PersonagemBase
{
    [CustomEditor(typeof(CampoGrama))]
    public class CampoGramaEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var campo = (CampoGrama)target;
            if (GUILayout.Button("Regenerar chunks da grama"))
            {
                campo.Gerar();
                SceneView.RepaintAll();
            }
            using (new EditorGUI.DisabledScope(Application.isPlaying || !campo.TerrainAtual))
            {
                if (GUILayout.Button("Preencher camadas vazias com manchas procedurais"))
                    Preencher(campo);
            }
        }

        // Operação explícita, somente para o primeiro preenchimento. Regenerar só lê os mapas.
        static void Preencher(CampoGrama campo)
        {
            var t = campo.TerrainAtual;
            var d = t.terrainData;
            int res = d.detailResolution;
            if (res == 0 || campo.malhas == null || campo.malhas.Length != 3) return;
            var prototipos = d.detailPrototypes;
            var camadas = new[] { -1, -1, -1 };
            for (int i = 0; i < prototipos.Length; i++)
            {
                var modelo = prototipos[i].prototype;
                var filtro = modelo ? modelo.GetComponentInChildren<MeshFilter>() : null;
                int tipo = filtro && filtro.sharedMesh ? Array.IndexOf(campo.malhas, filtro.sharedMesh) : -1;
                if (tipo >= 0) camadas[tipo] = i;
            }
            if (Array.IndexOf(camadas, -1) >= 0)
            {
                Debug.LogWarning("Adicione os três modelos de grama em Paint Details antes de preencher.", campo);
                return;
            }
            var mapas = new int[3][,];
            for (int i = 0; i < mapas.Length; i++)
            {
                mapas[i] = d.GetDetailLayer(0, 0, res, res, camadas[i]);
                foreach (int valor in mapas[i])
                    if (valor != 0)
                    {
                        Debug.Log("O Terrain já tem grama pintada. O preenchimento inicial requer três camadas vazias.", campo);
                        return;
                    }
            }
            var origem = t.GetPosition();
            var tamanho = d.size;
            campo.DistribuirProcedural((p, tipo, escala, giro) =>
            {
                int x = Mathf.FloorToInt((p.x - origem.x) / tamanho.x * res);
                int z = Mathf.FloorToInt((p.z - origem.z) / tamanho.z * res);
                if (x >= 0 && z >= 0 && x < res && z < res) mapas[tipo][z, x]++;
            });
            float porTufo = d.detailScatterMode == DetailScatterMode.CoverageMode
                ? d.maxDetailScatterPerRes / (campo.densidadeCobertura * (tamanho.x / res) * (tamanho.z / res))
                : 1f;
            Undo.RegisterCompleteObjectUndo(d, "Preenchimento inicial da grama");
            for (int i = 0; i < mapas.Length; i++)
            {
                for (int z = 0; z < res; z++)
                    for (int x = 0; x < res; x++)
                        mapas[i][z, x] = Mathf.Min(d.maxDetailScatterPerRes, Mathf.RoundToInt(mapas[i][z, x] * porTufo));
                d.SetDetailLayer(0, 0, camadas[i], mapas[i]);
            }
            EditorUtility.SetDirty(d);
            campo.AtualizarPintura();
            SceneView.RepaintAll();
        }
    }
}
