using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Quanto tempo os corpos ficam no chao. Ficam pelo menos 'DuracaoMinima' segundos (mesmo que o prefab/spawner
    /// peca menos) e no maximo 'Maximo' corpos ao mesmo tempo: passando disso, os mais antigos afundam e somem.
    /// Parados, os corpos nao custam fisica (o ragdoll congela na pose em que caiu).
    /// </summary>
    public static class Corpos
    {
        public static float DuracaoMinima = 300f;
        public static int Maximo = 60;

        static readonly List<Object> lista = new List<Object>();

        public static void Registrar(Object corpo) { if (!lista.Contains(corpo)) lista.Add(corpo); }
        public static void Remover(Object corpo) => lista.Remove(corpo);

        /// <summary>True quando este corpo deve comecar a sumir.</summary>
        public static bool DeveSumir(Object corpo, float tempoMorto, float sumirDepoisDe)
        {
            lista.RemoveAll(o => !o);
            if (sumirDepoisDe > 0f && tempoMorto >= Mathf.Max(sumirDepoisDe, DuracaoMinima)) return true;
            int i = lista.IndexOf(corpo);
            return i >= 0 && i < lista.Count - Maximo;
        }
    }
}
