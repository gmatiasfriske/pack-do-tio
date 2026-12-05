using System;
using System.IO;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace PackDoTio
{
    // Acessibilidade do CHAT (painel de mensagens - NAO o balao da cabeca)
    public static class ChatModule
    {
        private static ManualLogSource log;
        private static int offScroll = -1, offBg = -1, offLog = -1, offChat = -1;
        private static bool init = false;
        private static int frames = 0;
        private static UnityEngine.UI.ScrollRect srRef = null;
        private static UnityEngine.UI.Image indBg = null;
        private static long verSalva = -1;
        private static bool temNova = false;

        private static void Dbg(string msg)
        {
            try { log?.LogInfo("[Chat] " + msg); } catch { }
            try
            {
                using (var fs = new FileStream(@"G:\JADE\mods\pack-do-tio\ChatDebug.txt", FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (var sw = new StreamWriter(fs)) { sw.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " " + msg); sw.Flush(); }
            }
            catch { }
        }

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            log.LogInfo("[Chat] modulo carregado");
        }

        [HarmonyPatch(typeof(JadeClientUI), "LateUpdate")]
        public static class Patch
        {
            static void Postfix(JadeClientUI __instance)
            {
                try
                {
                    frames++;
                    if (!init)
                    {
                        offScroll = Native.Offset(typeof(JadeClientUI), "chatScroll");
                        offBg = Native.Offset(typeof(JadeClientUI), "chatBackground");
                        offLog = Native.Offset(typeof(JadeClientUI), "chatLog");
                        offChat = Native.Offset(typeof(JadeClientUI), "chat");
                        Dbg("offsets scroll=" + offScroll + " bg=" + offBg + " log=" + offLog + " chat=" + offChat);
                        init = true;
                    }

                    // diagnostico: tipos reais dos campos (a cada 300 frames)
                    if (frames % 300 == 1)
                    {
                        Dbg("TIPOS:");
                        Tipar("chatScroll", __instance, offScroll);
                        Tipar("chatBackground", __instance, offBg);
                        Tipar("chatLog", __instance, offLog);
                    }

                    // 2) fundo legivel SEMPRE (todo frame) - varios tipos possiveis
                    if (offBg >= 0)
                    {
                        IntPtr bp = Native.ReadRef(__instance.Pointer, offBg);
                        if (bp != IntPtr.Zero)
                        {
                            var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(bp);
                            if (ob != null)
                            {
                                var img = ob as UnityEngine.UI.Image;
                                if (img == null) { try { img = ob.Cast<UnityEngine.UI.Image>(); } catch { } }
                                if (img != null)
                                {
                                    // O jogo desliga o Image (Behaviour.enabled=false) ao fechar.
                                    // So mudar color.a NAO adianta - precisa religar o componente.
                                    if (!img.enabled) img.enabled = true;
                                    var go = img.gameObject;
                                    if (go != null && !go.activeSelf) go.SetActive(true);
                                    var c = img.color;
                                    if (c.a < 0.8f) { c.a = 0.85f; img.color = c; }

                                    // INDICADOR de mensagem nova (brilho no canto do chat)
                                    if (indBg == null)
                                    {
                                        try
                                        {
                                            var indGo = new GameObject("PackChatNew");
                                            indGo.transform.SetParent(img.transform, false);
                                            indBg = indGo.AddComponent<UnityEngine.UI.Image>();
                                            indBg.color = new Color(1f, 0.85f, 0f, 0.9f);
                                            indBg.raycastTarget = false;
                                            indBg.rectTransform.sizeDelta = new Vector2(14f, 14f);
                                            indBg.rectTransform.anchoredPosition = new Vector2(
                                                img.rectTransform.rect.width / 2f - 12f,
                                                img.rectTransform.rect.height / 2f - 12f);
                                            indBg.gameObject.SetActive(false);
                                        }
                                        catch { }
                                    }
                                }
                                else
                                {
                                    // pode ser GameObject ou CanvasGroup
                                    try
                                    {
                                        var go = ob.Cast<GameObject>();
                                        if (go != null && !go.activeSelf) go.SetActive(true);
                                    }
                                    catch { }
                                    try
                                    {
                                        var cg = ob.Cast<CanvasGroup>();
                                        if (cg != null && cg.alpha < 0.8f) cg.alpha = 0.85f;
                                    }
                                    catch { }
                                }
                            }
                        }
                    }

                    // chatLog (CanvasGroup) - manter visivel tambem
                    if (offLog >= 0)
                    {
                        IntPtr lp = Native.ReadRef(__instance.Pointer, offLog);
                        if (lp != IntPtr.Zero)
                        {
                            var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(lp);
                            if (ob != null)
                            {
                                var cg = ob as CanvasGroup;
                                if (cg == null) { try { cg = ob.Cast<CanvasGroup>(); } catch { } }
                                if (cg != null)
                                {
                                    if (cg.alpha < 0.8f) cg.alpha = 0.85f;
                                    if (!cg.enabled) cg.enabled = true;
                                    if (!cg.blocksRaycasts) cg.blocksRaycasts = true;
                                }
                            }
                        }
                    }

                    // 3) scroll suave (uma vez)
                    if (offScroll >= 0 && frames < 5)
                    {
                        IntPtr sp = Native.ReadRef(__instance.Pointer, offScroll);
                        if (sp != IntPtr.Zero)
                        {
                            var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(sp);
                            if (ob != null)
                            {
                                var sr = ob as ScrollRect;
                                if (sr == null) { try { sr = ob.Cast<ScrollRect>(); } catch { } }
                                if (sr != null)
                                {
                                    sr.scrollSensitivity = 2.0f;
                                    srRef = sr;
                                    Dbg("scrollSensitivity=2.0 aplicado");
                                }

                                // INDICADOR: detectar mensagem nova pelo ScrollRect
                                // (quando o usuario esta rolado para cima, normalizedPosition.y < 1)
                                if (frames < 5)
                                    Dbg("scrollRect type ok, normalized=" + sr.normalizedPosition);
                            }
                        }
                    }

                    // VERSAO do chat: compara chat.Version para detectar mensagem nova
                    if (offChat >= 0)
                    {
                        IntPtr cp = Native.ReadRef(__instance.Pointer, offChat);
                        if (cp != IntPtr.Zero)
                        {
                            var cob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(cp);
                            if (cob != null)
                            {
                                var pc = cob as PlayerChat;
                                if (pc == null) { try { pc = cob.Cast<PlayerChat>(); } catch { } }
                                if (pc != null)
                                {
                                    long v = pc.Version;
                                    if (verSalva < 0) verSalva = v;
                                    if (v != verSalva)
                                    {
                                        verSalva = v;
                                        // so acende se o usuario estiver rolado para cima (longe das recentes)
                                        if (srRef == null || srRef.normalizedPosition.y > 0.01f)
                                            temNova = true;
                                    }
                                }
                            }
                        }
                    }

                    // se o usuario chegou nas mensagens recentes (scroll no fim), apaga o aviso
                    if (temNova && srRef != null && srRef.normalizedPosition.y <= 0.01f)
                        temNova = false;

                    // piscar o indicador (alpha oscilando) se tiver mensagem nova
                    if (indBg != null)
                    {
                        if (temNova)
                        {
                            if (!indBg.gameObject.activeSelf) indBg.gameObject.SetActive(true);
                            float a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 4f));
                            var ic = indBg.color; ic.a = a; indBg.color = ic;
                        }
                        else if (indBg.gameObject.activeSelf)
                            indBg.gameObject.SetActive(false);
                    }
                }
                catch (Exception e)
                {
                    if (frames % 300 == 0) Dbg("ERRO: " + e.Message);
                }
            }

            // usuario clicou no indicador / chegou ao fim: limpar o aviso
            static void Limpar()
            {
                temNova = false;
                if (indBg != null) indBg.gameObject.SetActive(false);
            }

            private static void Tipar(string nome, JadeClientUI inst, int off)
            {
                try
                {
                    if (off < 0) { Dbg("  " + nome + " offset=-1"); return; }
                    IntPtr p = Native.ReadRef(inst.Pointer, off);
                    if (p == IntPtr.Zero) { Dbg("  " + nome + " ptr=ZERO"); return; }
                    var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                        .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(p);
                    Dbg("  " + nome + " tipo=" + (ob == null ? "null" : ob.GetType().FullName));

                    bool img = false, go = false, cg = false;
                    if (ob != null)
                    {
                        try { img = ob.Cast<UnityEngine.UI.Image>() != null; } catch { }
                        try { go = ob.Cast<GameObject>() != null; } catch { }
                        try { cg = ob.Cast<CanvasGroup>() != null; } catch { }
                    }
                    Dbg("     Image=" + img + " GameObject=" + go + " CanvasGroup=" + cg);
                }
                catch (Exception e) { Dbg("  " + nome + " ERRO: " + e.Message); }
            }
        }
    }
}