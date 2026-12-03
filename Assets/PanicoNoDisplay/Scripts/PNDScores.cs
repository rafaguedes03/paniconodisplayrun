using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PanicoNoDisplay
{
    [Serializable]
    public class PNDScoreEntry
    {
        public string name;
        public int score;
    }

    [Serializable]
    class PNDScoreFile
    {
        public List<PNDScoreEntry> entries = new List<PNDScoreEntry>();
    }

    /// <summary>
    /// Ranking do minijogo (TOP 5). Fica salvo em um arquivo JSON na pasta de dados do jogo
    /// (Application.persistentDataPath), então continua lá depois de fechar o jogo.
    /// O nome do jogador NÃO é lembrado: cada pessoa digita o seu ao entrar no ranking.
    /// </summary>
    public static class PNDScores
    {
        public const int TopCount = 5;
        public const int MaxNameLength = 10;
        const string FileName = "panico_no_display_ranking.json";

        static List<PNDScoreEntry> cache;

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Lista ordenada do maior para o menor score (no máximo TopCount itens).</summary>
        public static List<PNDScoreEntry> Top
        {
            get
            {
                if (cache == null) Load();
                return cache;
            }
        }

        public static int Best => Top.Count > 0 ? Top[0].score : 0;

        /// <summary>O score entra no TOP 5?</summary>
        public static bool Qualifies(int score)
        {
            if (score <= 0) return false;
            return Top.Count < TopCount || score > Top[Top.Count - 1].score;
        }

        /// <summary>Adiciona o score e devolve a posição (0 = primeiro) ou -1 se não entrou.</summary>
        public static int Add(string name, int score)
        {
            var list = Top;
            name = string.IsNullOrWhiteSpace(name) ? "JOGADOR" : name.Trim();
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);

            // Em caso de empate, quem fez primeiro fica na frente
            int index = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                if (score > list[i].score)
                {
                    index = i;
                    break;
                }
            }
            if (index >= TopCount) return -1;

            list.Insert(index, new PNDScoreEntry { name = name, score = score });
            while (list.Count > TopCount) list.RemoveAt(list.Count - 1);
            Save();
            return index;
        }

        /// <summary>Apaga o ranking inteiro.</summary>
        public static void Clear()
        {
            cache = new List<PNDScoreEntry>();
            Save();
        }

        // No navegador (WebGL) não há pasta de arquivos: o ranking fica no PlayerPrefs,
        // que o Unity guarda no armazenamento do próprio navegador (IndexedDB).
        const string WebKey = "PanicoNoDisplay_Ranking";

        static string ReadRaw()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return PlayerPrefs.GetString(WebKey, "");
#else
            return File.Exists(FilePath) ? File.ReadAllText(FilePath) : "";
#endif
        }

        static void WriteRaw(string json)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PlayerPrefs.SetString(WebKey, json);
            PlayerPrefs.Save();
#else
            File.WriteAllText(FilePath, json);
#endif
        }

        static void Load()
        {
            cache = new List<PNDScoreEntry>();
            try
            {
                string raw = ReadRaw();
                if (string.IsNullOrEmpty(raw)) return;
                var data = JsonUtility.FromJson<PNDScoreFile>(raw);
                if (data == null || data.entries == null) return;
                foreach (var e in data.entries)
                {
                    if (e == null || e.score <= 0) continue;
                    if (string.IsNullOrWhiteSpace(e.name)) e.name = "JOGADOR";
                    cache.Add(e);
                }
                cache.Sort((a, b) => b.score.CompareTo(a.score));
                while (cache.Count > TopCount) cache.RemoveAt(cache.Count - 1);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Pânico no Display] Não foi possível ler o ranking: " + ex.Message);
            }
        }

        static void Save()
        {
            try
            {
                var data = new PNDScoreFile { entries = cache };
                WriteRaw(JsonUtility.ToJson(data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Pânico no Display] Não foi possível salvar o ranking: " + ex.Message);
            }
        }

        // ---------------- Quadro do TOP 5 (menu e tela de fim) ----------------

        /// <summary>Monta o quadro com os 5 melhores. 'highlight' destaca uma posição (o score recém-salvo).</summary>
        public static RectTransform BuildBoard(Transform parent, int highlight = -1)
        {
            var panel = PNDUI.FramePanel("Ranking", parent, false);
            var rt = panel.rectTransform;

            var box = PNDUI.G(PNDUI.Rect("VBox", rt), 0, 0, 1, 1, 14, 10, -14, -14);
            PNDUI.VBox(box, 3f);

            PNDUI.Label("Title", box, "TOP " + TopCount, 16, new Color(0.37f, 0.99f, 0.57f), TextAlignmentOptions.Center, 4, Color.black);

            var list = Top;
            for (int i = 0; i < TopCount; i++)
            {
                bool has = i < list.Count;
                Color c = i == highlight ? new Color(0.37f, 0.99f, 0.57f)
                    : has ? new Color(0.92f, 0.92f, 0.95f)
                    : new Color(0.5f, 0.5f, 0.55f);

                var row = PNDUI.Rect("Row" + i, box);
                PNDUI.HBox(row, 6f, TextAnchor.MiddleLeft);

                var pos = PNDUI.Label("Pos", row, (i + 1) + ".", 14, c);
                PNDUI.Layout(pos, 18, -1, 18, -1);
                var name = PNDUI.Label("Name", row, has ? list[i].name : "---", 14, c);
                PNDUI.Layout(name, flexW: 1);
                PNDUI.Label("Score", row, has ? list[i].score.ToString() : "", 14, c, TextAlignmentOptions.Right);
            }
            return rt;
        }

        /// <summary>Quadro do TOP 5 da tela de início, com a moldura da arte (art/menu/panel_ranking).</summary>
        public static RectTransform BuildMenuBoard(Transform parent)
        {
            var rt = PNDUI.Rect("Ranking", parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = PND.Spr("art/menu/panel_ranking");
            img.raycastTarget = false;

            var box = PNDUI.G(PNDUI.Rect("VBox", rt), 0, 0, 1, 1, 9, 7, -9, -7);
            PNDUI.VBox(box, 2f, TextAnchor.UpperCenter);

            PNDUI.Label("Title", box, "TOP " + TopCount, 15, new Color(0.37f, 0.99f, 0.57f), TextAlignmentOptions.Center, 4, Color.black);

            var list = Top;
            for (int i = 0; i < TopCount; i++)
            {
                bool has = i < list.Count;
                Color c = !has ? new Color(0.45f, 0.52f, 0.62f)
                    : i == 0 ? new Color(1f, 0.85f, 0.3f)   // 1º lugar em dourado
                    : new Color(0.9f, 0.94f, 0.99f);

                var row = PNDUI.Rect("Row" + i, box);
                PNDUI.HBox(row, 4f, TextAnchor.MiddleLeft);

                var pos = PNDUI.Label("Pos", row, (i + 1) + ".", 11, c);
                PNDUI.Layout(pos, 12, -1, 12, -1);
                var name = PNDUI.Label("Name", row, has ? list[i].name : "---", 11, c);
                name.overflowMode = TextOverflowModes.Ellipsis; // nome comprido vira "NOMECOMP..."
                PNDUI.Layout(name, 0, -1, 0, -1, 1);
                var score = PNDUI.Label("Score", row, has ? list[i].score.ToString() : "", 11, c, TextAlignmentOptions.Right);
                PNDUI.Layout(score, minW: 28);
            }
            return rt;
        }
    }
}
