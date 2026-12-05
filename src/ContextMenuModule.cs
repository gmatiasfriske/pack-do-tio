using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PackDoTio
{
    // Adiciona "Mandar mensagem privada" no menu do botao direito
    // (JadePlayerContextMenu). A acao chama JadeClientUI.BeginWhisper(nome),
    // que ja e patchado pelo 2.0 (abre o chat com "! Nome " e registra o contato).
    public static class ContextMenuModule
    {
        private const string NOME_LINHA = "PackDoTioWhisperRow";
        private static string alvoAtual = "";
        private static RectTransform linhaRt;
        private static GameObject linhaGo;

        private static void Dbg(string s) { MinimapZoomModule.Dbg("[Menu] " + s); }

        [HarmonyPatch(typeof(JadePlayerContextMenu), "RefreshLabels")]
        public static class PatchRefresh
        {
            static void Postfix(JadePlayerContextMenu __instance)
            {
                try { Montar(__instance); }
                catch (Exception e) { Dbg("ERRO montar: " + e.GetType().Name + " " + e.Message); }
            }
        }

        private static void Montar(JadePlayerContextMenu menu)
        {
            // painel do menu (o campo panel e um RectTransform)
            RectTransform prt = null;
            try { prt = menu.panel; } catch { }
            if (prt == null) return;

            // nome do alvo
            string nome = null;
            try { if (!string.IsNullOrEmpty(menu.chatPlayerName)) nome = menu.chatPlayerName; } catch { }
            if (string.IsNullOrEmpty(nome))
            {
                try { if (menu.playerName != null) nome = menu.playerName.text; } catch { }
            }
            if (string.IsNullOrEmpty(nome)) return;
            alvoAtual = nome;

            // ultima acao (a mais baixa no menu)
            Transform ultima = null;
            float menorY = float.MaxValue;
            try
            {
                var actions = menu.actions;
                if (actions != null)
                {
                    foreach (var b in actions)
                    {
                        if (b == null) continue;
                        var t = b.transform;
                        if (t.position.y < menorY) { menorY = t.position.y; ultima = t; }
                    }
                }
            }
            catch { }
            if (ultima == null) return;

            // reutiliza ou cria a linha
            var existente = prt.Find(NOME_LINHA);
            if (existente == null)
            {
                var clone = UnityEngine.Object.Instantiate(ultima.gameObject, prt);
                clone.name = NOME_LINHA;
                existente = clone.transform;

                var txt = clone.GetComponentInChildren<TMP_Text>();
                if (txt != null)
                {
                    txt.text = "Mensagem privada";
                    txt.fontSize = Mathf.Min(txt.fontSize, 13f);
                    txt.enableAutoSizing = false;
                    try
                    {
                        var labels = menu.labels;
                        if (labels != null && labels.Length > 2 && labels[2] != null)
                            txt.color = labels[2].color; // cor normal (Inspect)
                    }
                    catch { }
                }

                var cg = clone.GetComponent<CanvasGroup>();
                if (cg != null) { cg.interactable = true; cg.blocksRaycasts = true; }

                CriarBolinha(clone.transform);

                var btn = clone.GetComponent<Button>();
                if (btn != null)
                {
                    btn.interactable = true;
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener((UnityAction)(() =>
                    {
                        try
                        {
                            var ui = WhisperContactsModule.ObterUI();
                            if (ui != null) ui.BeginWhisper(alvoAtual);
                            menu.Close();
                        }
                        catch (Exception e) { Dbg("ERRO clique: " + e.Message); }
                    }));
                }
                linhaGo = clone;
                linhaRt = clone.GetComponent<RectTransform>();
                Dbg("linha privada criada");
            }

            // posiciona abaixo da ultima acao
            float rowH = 0f;
            try { rowH = menu.rowHeight; } catch { }
            if (rowH <= 0f) rowH = 32f;
            existente.position = new Vector3(ultima.position.x, ultima.position.y - rowH, ultima.position.z);

            // expande o painel para caber a nova linha
            float alturaNormal = 0f;
            try { alturaNormal = menu.normalHeight; } catch { }
            if (alturaNormal <= 0f) alturaNormal = prt.sizeDelta.y;
            prt.sizeDelta = new Vector2(prt.sizeDelta.x, alturaNormal + rowH);

            linhaGo = existente.gameObject;
            linhaRt = existente.GetComponent<RectTransform>();
            Dbg("linha privada nome='" + nome + "' ultimaY=" + menorY + " rowH=" + rowH +
                " painel=" + prt.sizeDelta);
        }

        private static Sprite bolinhaSprite;

        private static Sprite BolinhaSprite()
        {
            if (bolinhaSprite != null) return bolinhaSprite;
            int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - (size - 1) / 2f;
                    float dy = y - (size - 1) / 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / (size / 2f);
                    tex.SetPixel(x, y, d <= 1f ? Color.white : Color.clear);
                }
            tex.Apply();
            bolinhaSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return bolinhaSprite;
        }

        private static void CriarBolinha(Transform pai)
        {
            try
            {
                if (pai == null || pai.Find("PackDoTioDot") != null) return;
                var go = new GameObject("PackDoTioDot");
                go.transform.SetParent(pai, false);
                var img = go.AddComponent<Image>();
                img.sprite = BolinhaSprite();
                img.color = new Color(1f, 0.9f, 0.2f, 1f);
                img.raycastTarget = false;
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-4f, -4f);
                rt.sizeDelta = new Vector2(8f, 8f);
            }
            catch { }
        }

        // Se o menu tentar fechar/consumir o clique em cima da nossa linha,
        // deixa o Button dela receber o clique.
        [HarmonyPatch(typeof(JadePlayerContextMenu), "HandleInput")]
        public static class PatchInput
        {
            static bool Prefix()
            {
                try
                {
                    if (linhaRt == null || !linhaRt.gameObject.activeInHierarchy) return true;
                    var mouse = UnityEngine.InputSystem.Mouse.current;
                    if (mouse == null) return true;
                    Vector2 mp = mouse.position.ReadValue();
                    if (RectTransformUtility.RectangleContainsScreenPoint(linhaRt, mp, null))
                        return false;
                }
                catch { }
                return true;
            }
        }
    }
}
