using System;
using System.IO;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PackDoTio
{
    // Acessibilidade do CHAT (painel de mensagens - NAO o balao da cabeca)
    public static class ChatModule
    {
        private static ManualLogSource log;
        private static int offScroll = -1, offBg = -1, offLog = -1, offChat = -1, offInput = -1;
        private static bool init = false;
        private static int frames = 0;
        private static ScrollRect srRef = null;
        private static Image indBg = null;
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
                        offInput = Native.Offset(typeof(JadeClientUI), "chatInput");
                        Dbg("offsets scroll=" + offScroll + " bg=" + offBg + " log=" + offLog + " chat=" + offChat + " input=" + offInput);
                        init = true;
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
                                var img = ob as Image;
                                if (img == null) { try { img = ob.Cast<Image>(); } catch { } }
                                if (img != null)
                                {
                                    if (!img.enabled) img.enabled = true;
                                    var go = img.gameObject;
                                    if (go != null && !go.activeSelf) go.SetActive(true);
                                    var c = img.color;
                                    if (c.a < 0.8f) { c.a = 0.85f; img.color = c; }

                                    if (indBg == null)
                                    {
                                        try
                                        {
                                            var indGo = new GameObject("PackChatNew");
                                            indGo.transform.SetParent(img.transform, false);
                                            indBg = indGo.AddComponent<Image>();
                                            indBg.color = new Color(1f, 0.85f, 0f, 0.9f);
                                            indBg.raycastTarget = false;
                                            indBg.rectTransform.sizeDelta = new Vector2(14f, 14f);
                                            indBg.rectTransform.anchoredPosition = new Vector2(
                                                img.rectTransform.rect.width / 2f - 12f,
                                                -img.rectTransform.rect.height / 2f + 12f);
                                            indBg.gameObject.SetActive(false);
                                        }
                                        catch { }
                                    }
                                }
                                else
                                {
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

                    // chatLog (CanvasGroup) - manter visivel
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
                                    sr.scrollSensitivity = 5.0f;
                                    srRef = sr;
                                    Dbg("scrollSensitivity=2.0 aplicado");
                                }
                            }
                        }
                    }

                    WhisperContactsModule.Tick(__instance);
                    UpdateNoticeModule.Tick(__instance);
                    SafetyModule.Tick(__instance);

                    // foco no campo de texto
                    if (offInput >= 0)
                    {
                        IntPtr p = Native.ReadRef(__instance.Pointer, offInput);
                        if (p != IntPtr.Zero)
                        {
                            var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(p);
                            var inp = ob as TMP_InputField;
                            if (inp == null && ob != null) { try { inp = ob.Cast<TMP_InputField>(); } catch { } }
                            if (inp != null && !inp.isFocused) { try { inp.ActivateInputField(); } catch { } }
                        }
                    }

                    // VERSAO do chat: detectar mensagem nova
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
                                        if (srRef == null || srRef.normalizedPosition.y > 0.01f)
                                            temNova = true;
                                    }
                                }
                            }
                        }
                    }

                    if (temNova && srRef != null && srRef.normalizedPosition.y <= 0.01f)
                        temNova = false;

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
                    if (frames % 300 == 1) Dbg("ERRO: " + e.Message);
                }
            }

            // Cursor: ao abrir o chat, colar no FIM do texto (depois do prefixo)
            [HarmonyPatch(typeof(JadeClientUI), "OpenChat")]
            public static class CursorPatch
            {
                // Prefix: restaurar canal persistente ANTES do jogo criar o draft
                static void Prefix(JadeClientUI __instance)
                {
                    try
                    {
                        if (ChatShortcutsModule.CanalPersistente >= 0)
                            ChatShortcutsModule.DefinirCanal(__instance, ChatShortcutsModule.CanalPersistente);
                    }
                    catch { }
                }

                static void Postfix(JadeClientUI __instance)
                {
                    try
                    {
                        int off = Native.Offset(typeof(JadeClientUI), "chatInput");
                        if (off < 0) return;
                        IntPtr p = Native.ReadRef(__instance.Pointer, off);
                        if (p == IntPtr.Zero) return;
                        var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                            .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(p);
                        if (ob == null) return;
                        var input = ob as TMP_InputField;
                        if (input == null) { try { input = ob.Cast<TMP_InputField>(); } catch { } }
                        if (input == null) return;

                        string txt = input.text ?? "";
                        int canal = ChatShortcutsModule.LerCanal(__instance);
                        string novo = ChatShortcutsModule.PrepararTextoAoAbrir(txt, canal);

                        if (!input.isFocused) input.ActivateInputField();
                        if (novo != txt) ChatShortcutsModule.SetSemEvento(input, novo);
                        input.caretPosition = novo.Length;
                        input.MoveTextEnd(false);
                        WhisperContactsModule.ChatAberto(true);
                        Dbg("Cursor: '" + novo + "' caret=" + input.caretPosition + " canal=" + canal);
                    }
                    catch { }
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
                }
                catch { }
            }
        }
    }
}