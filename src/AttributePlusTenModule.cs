using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PackDoTio
{
    // MELHORIA 1 - botoes +10 / -10 pontos de atributo (com "segurar")
    //
    // JadeCharacterPanels.spendButtons  : Button[] (botoes de +1)
    // JadeCharacterPanels.refundButtons : Button[] (botoes de -1)
    // StageAttributePoint(byte i) / UndoAttributePoint(byte i) mexem 1 ponto no rascunho
    // RefreshAttributeButtons atualiza a UI; Stage/Undo ja atualizam a previa.
    //
    // Clonamos os botoes +1/-1 abaixo do -1. Os clones so aparecem quando ha
    // pontos para distribuir (+10) ou pontos no rascunho para remover (-10).
    // O "segurar" e detectado no Tick do painel (mouse pressionado sobre o clone).
    public static class AttributePlusTenModule
    {
        private class HoldInfo
        {
            public JadeCharacterPanels painel;
            public int idx;
            public int step;
            public RectTransform rt;
            public bool ativo;
            public float proximo;
        }

        private static ManualLogSource log;
        private const string PREFIXO_MAIS = "PackDoTioPlus10_";
        private const string PREFIXO_MENOS = "PackDoTioMinus10_";
        private const int PONTOS = 10;
        private static readonly List<HoldInfo> holds = new List<HoldInfo>();

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            log.LogInfo("[+10] modulo carregado");
        }

        private static void Dbg(string s) { log?.LogInfo("[+10] " + s); }

        private static Button[] Spend(JadeCharacterPanels p)
        {
            try { return p.spendButtons; } catch { return null; }
        }

        private static Button[] Refund(JadeCharacterPanels p)
        {
            try { return p.refundButtons; } catch { return null; }
        }

        private static Button CriarClone(Button original, Transform pai, string nome, string texto)
        {
            var clone = UnityEngine.Object.Instantiate(original.gameObject, pai);
            clone.name = nome;
            var txt = clone.GetComponentInChildren<TextMeshProUGUI>();
            if (txt != null)
            {
                txt.text = texto;
                txt.fontSize = Mathf.Min(txt.fontSize, 10f);
                txt.enableAutoSizing = false;
            }
            var btn = clone.GetComponent<Button>();
            if (btn != null) btn.onClick.RemoveAllListeners();
            return btn;
        }

        private static void CriarBotoes(JadeCharacterPanels painel)
        {
            try
            {
                var spend = Spend(painel);
                var refund = Refund(painel);
                if (spend == null) return;

                for (int i = 0; i < spend.Length && i < 5; i++)
                {
                    var mais1 = spend[i];
                    var menos1 = refund != null && i < refund.Length ? refund[i] : null;
                    if (mais1 == null) continue;
                    var pai = mais1.transform.parent;
                    if (pai == null) continue;

                    if (pai.Find(PREFIXO_MAIS + i) == null)
                        CriarClone(mais1, pai, PREFIXO_MAIS + i, "+10");

                    if (menos1 != null && pai.Find(PREFIXO_MENOS + i) == null)
                        CriarClone(menos1, pai, PREFIXO_MENOS + i, "-10");

                    var ort = mais1.GetComponent<RectTransform>();
                    var rrt = menos1 != null ? menos1.GetComponent<RectTransform>() : null;
                    if (ort != null && rrt != null)
                        Dbg("attr " + i + " mais1=" + ort.anchoredPosition + " menos1=" + rrt.anchoredPosition +
                            " size=" + rrt.rect.size + " pivot=" + rrt.pivot + " pai=" + pai.name);
                }

                RegistrarHolds(painel);
                Posicionar(painel);
                AtualizarVisibilidade(painel);
            }
            catch (Exception e) { Dbg("ERRO criar: " + e.GetType().Name + " " + e.Message); }
        }

        private static void RegistrarHolds(JadeCharacterPanels painel)
        {
            holds.Clear();
            var spend = Spend(painel);
            if (spend == null) return;
            for (int i = 0; i < spend.Length && i < 5; i++)
            {
                var mais1 = spend[i];
                if (mais1 == null) continue;
                var pai = mais1.transform.parent;
                if (pai == null) continue;

                var tMais = pai.Find(PREFIXO_MAIS + i);
                if (tMais != null)
                    holds.Add(new HoldInfo { painel = painel, idx = i, step = PONTOS, rt = tMais.GetComponent<RectTransform>() });

                var tMenos = pai.Find(PREFIXO_MENOS + i);
                if (tMenos != null)
                    holds.Add(new HoldInfo { painel = painel, idx = i, step = -PONTOS, rt = tMenos.GetComponent<RectTransform>() });
            }
        }

        private static bool Aplicar(JadeCharacterPanels painel, int idx, int quantidade)
        {
            int feitos = 0;
            try
            {
                int n = Math.Abs(quantidade);
                for (int k = 0; k < n; k++)
                {
                    try
                    {
                        if (quantidade > 0)
                        {
                            if (painel.DraftRemainingPoints <= 0) break;
                            painel.StageAttributePoint((byte)idx);
                        }
                        else
                        {
                            if (!painel.CanUndoAttributePoint((byte)idx)) break;
                            painel.UndoAttributePoint((byte)idx);
                        }
                        feitos++;
                    }
                    catch { break; }
                }
                if (feitos > 0) { try { painel.RefreshAttributeButtons(); } catch { } }
            }
            catch { }
            return feitos > 0;
        }

        private static void ProcessarHolds()
        {
            if (holds.Count == 0) return;
            try
            {
                var mouse = Mouse.current;
                if (mouse == null) return;
                bool apertado = mouse.leftButton.isPressed;
                Vector2 mp = mouse.position.ReadValue();
                float agora = Time.unscaledTime;

                foreach (var h in holds)
                {
                    if (h.rt == null || !h.rt.gameObject.activeInHierarchy) { h.ativo = false; continue; }
                    bool sobre = apertado && RectTransformUtility.RectangleContainsScreenPoint(h.rt, mp, null);
                    if (!sobre) { h.ativo = false; continue; }

                    if (!h.ativo)
                    {
                        h.ativo = true;
                        Aplicar(h.painel, h.idx, h.step);
                        h.proximo = agora + 0.40f;
                    }
                    else if (agora >= h.proximo)
                    {
                        bool ok = Aplicar(h.painel, h.idx, h.step);
                        h.proximo = agora + 0.05f;
                        if (!ok) h.ativo = false;
                    }
                }
            }
            catch { }
        }

        private static void Posicionar(JadeCharacterPanels painel)
        {
            try
            {
                var spend = Spend(painel);
                var refund = Refund(painel);
                if (spend == null) return;

                for (int i = 0; i < spend.Length && i < 5; i++)
                {
                    var mais1 = spend[i];
                    var menos1 = refund != null && i < refund.Length ? refund[i] : null;
                    if (mais1 == null || menos1 == null) continue;
                    var pai = mais1.transform.parent;
                    if (pai == null) continue;

                    var rrt = menos1.GetComponent<RectTransform>();
                    var mais10 = pai.Find(PREFIXO_MAIS + i);
                    var menos10 = pai.Find(PREFIXO_MENOS + i);
                    if (rrt == null || mais10 == null || menos10 == null) continue;

                    float h = rrt.rect.height;
                    float passo = h + 4f;
                    var basePos = rrt.anchoredPosition;
                    float wBase = rrt.rect.width;
                    float w10 = Mathf.Max(wBase, 20f);
                    float dx = (w10 - wBase) * 0.5f;

                    var m10 = mais10.GetComponent<RectTransform>();
                    var n10 = menos10.GetComponent<RectTransform>();
                    m10.anchoredPosition = new Vector2(basePos.x - dx, basePos.y - passo);
                    n10.anchoredPosition = new Vector2(basePos.x - dx, basePos.y - 2f * passo);
                    m10.sizeDelta = new Vector2(w10, h);
                    n10.sizeDelta = new Vector2(w10, h);
                }
            }
            catch { }
        }

        private static void AtualizarVisibilidade(JadeCharacterPanels painel)
        {
            try
            {
                var spend = Spend(painel);
                if (spend == null) return;

                bool editando = false;
                int restantes = 0;
                try { editando = painel.CanEditAttributes; restantes = painel.DraftRemainingPoints; } catch { }

                for (int i = 0; i < spend.Length && i < 5; i++)
                {
                    var mais1 = spend[i];
                    if (mais1 == null) continue;
                    var pai = mais1.transform.parent;
                    if (pai == null) continue;

                    bool podeUndo = false;
                    try { podeUndo = painel.CanUndoAttributePoint((byte)i); } catch { }

                    var tMais = pai.Find(PREFIXO_MAIS + i);
                    if (tMais != null) tMais.gameObject.SetActive(editando && restantes > 0);

                    var tMenos = pai.Find(PREFIXO_MENOS + i);
                    if (tMenos != null) tMenos.gameObject.SetActive(editando && podeUndo);
                }
            }
            catch { }
        }

        [HarmonyPatch(typeof(JadeCharacterPanels), "InitializeAttributeActions")]
        public static class PatchInit
        {
            static void Postfix(JadeCharacterPanels __instance) { CriarBotoes(__instance); }
        }

        [HarmonyPatch(typeof(JadeCharacterPanels), "RefreshAttributeButtons")]
        public static class PatchRefresh
        {
            static void Postfix(JadeCharacterPanels __instance)
            {
                Posicionar(__instance);
                AtualizarVisibilidade(__instance);
            }
        }

        [HarmonyPatch(typeof(JadeCharacterPanels), "Tick")]
        public static class PatchTick
        {
            static void Postfix(JadeCharacterPanels __instance) { ProcessarHolds(); }
        }
    }
}
