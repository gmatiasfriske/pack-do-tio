using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace PackDoTio
{
    [BepInPlugin("com.tio.pack", "Pack do Tio", "3.1.0")]
    public class PackDoTioPlugin : BasePlugin
    {
        public override void Load()
        {
            Log.LogInfo("Pack do Tio v3.1.0 carregado.");

            // marcador de emergencia: se existir, o mod nao registra NENHUM patch
            if (SafetyModule.EstaDesativado())
            {
                Log.LogWarning("Pack do Tio desativado pelo marcador pack-do-tio.disabled. Use ATIVAR MOD.bat para religar.");
                return;
            }

            MinimapZoomModule.Init(Log);
            AttributePlusTenModule.Init(Log);
            TargetHealthBarModule.Init(Log);
            InventoryOrganizerModule.Init(Log);
            ChatModule.Init(Log);
            SafetyModule.Init(Log);
            UpdateNoticeModule.Init(Log);

            var h = new Harmony("com.tio.pack");

            // Patch manual INDIVIDUAL - cada um com seu proprio try/catch
            // Assim um patch ruim nao aborta os outros.
            PatcherTentar(h, Log, "JadeMapPanel.BeforeRender", typeof(JadeMapPanel), "BeforeRender",
                typeof(MinimapZoomModule.MapUpdatePatch), "Postfix");
            PatcherTentar(h, Log, "JadeMapPanel.AfterRender", typeof(JadeMapPanel), "AfterRender",
                typeof(MinimapZoomModule.AfterRenderPatch), "Postfix");
            PatcherTentar(h, Log, "JadeClientUI.LateUpdate", typeof(JadeClientUI), "LateUpdate",
                typeof(ChatModule.Patch), "Postfix");
            PatcherTentar(h, Log, "JadeClientUI.LateUpdate (coords)", typeof(JadeClientUI), "LateUpdate",
                typeof(MinimapZoomModule.ClientLateUpdatePatch), "Postfix");
            PatcherTentarAmbos(h, Log, "JadeClientUI.OpenChat", typeof(JadeClientUI), "OpenChat",
                typeof(ChatModule.Patch.CursorPatch), "Prefix", "Postfix");
            PatcherTentarAmbos(h, Log, "JadeClientUI.EditChat", typeof(JadeClientUI), "EditChat",
                typeof(ChatShortcutsModule.PatchEdit), "Prefix", "Postfix");
            PatcherTentarPrefix(h, Log, "JadeClientUI.SendChat", typeof(JadeClientUI), "SendChat",
                typeof(ChatShortcutsModule.PatchSend), "Prefix");
            PatcherTentarPrefix(h, Log, "JadeClientUI.CloseChat", typeof(JadeClientUI), "CloseChat",
                typeof(ChatShortcutsModule.PatchCloseChat), "Prefix");
            PatcherTentar(h, Log, "JadeClientUI.BeginWhisper", typeof(JadeClientUI), "BeginWhisper",
                typeof(ChatShortcutsModule.PatchBeginWhisper), "Postfix");
            PatcherTentar(h, Log, "PlayerChat.AddSystemLog", typeof(PlayerChat), "AddSystemLog",
                typeof(ChatShortcutsModule.PatchSystemLog), "Postfix");
            PatcherTentar(h, Log, "JadeMapPanel.Awake", typeof(JadeMapPanel), "Awake",
                typeof(MinimapZoomModule.PlayerStartPatch), "Postfix");
            PatcherTentar(h, Log, "SimpleMove.Start", typeof(SimpleMove), "Start",
                typeof(TargetHealthBarModule.Patch), "Postfix");
            PatcherTentar(h, Log, "JadeCharacterPanels.InitializeAttributeActions",
                typeof(JadeCharacterPanels), "InitializeAttributeActions",
                typeof(AttributePlusTenModule.PatchInit), "Postfix");
            PatcherTentar(h, Log, "JadeCharacterPanels.RefreshAttributeButtons",
                typeof(JadeCharacterPanels), "RefreshAttributeButtons",
                typeof(AttributePlusTenModule.PatchRefresh), "Postfix");
            PatcherTentar(h, Log, "JadeCharacterPanels.Tick",
                typeof(JadeCharacterPanels), "Tick",
                typeof(AttributePlusTenModule.PatchTick), "Postfix");
            PatcherTentar(h, Log, "JadePlayerContextMenu.RefreshLabels",
                typeof(JadePlayerContextMenu), "RefreshLabels",
                typeof(ContextMenuModule.PatchRefresh), "Postfix");
            PatcherTentarPrefix(h, Log, "JadePlayerContextMenu.HandleInput",
                typeof(JadePlayerContextMenu), "HandleInput",
                typeof(ContextMenuModule.PatchInput), "Prefix");
            PatcherTentar(h, Log, "JadeInventoryPanel.Draw",
                typeof(JadeInventoryPanel), "Draw",
                typeof(InventoryOrganizerModule.Patch), "Postfix");

            Log.LogInfo("PatchLoad concluido.");
        }

        private static void PatcherTentarAmbos(Harmony h, ManualLogSource log, string nome,
            Type tipoAlvo, string metodoNome, Type tipoPatch, string prefixNome, string postfixNome)
        {
            try
            {
                var mi = AccessTools.Method(tipoAlvo, metodoNome);
                if (mi == null)
                {
                    log.LogError("[PATCH FALHOU] " + nome + " - metodo nao encontrado");
                    return;
                }
                var pre = AccessTools.Method(tipoPatch, prefixNome);
                var pos = AccessTools.Method(tipoPatch, postfixNome);
                if (pre == null || pos == null)
                {
                    log.LogError("[PATCH FALHOU] " + nome + " - prefix/postfix nao encontrado");
                    return;
                }
                h.Patch(mi, prefix: new HarmonyMethod(pre), postfix: new HarmonyMethod(pos));
                log.LogInfo("[PATCH OK] " + nome);
            }
            catch (Exception e)
            {
                log.LogError("[PATCH ERRO] " + nome + " - " + e.Message);
            }
        }

        private static void PatcherTentarPrefix(Harmony h, ManualLogSource log, string nome,
            Type tipoAlvo, string metodoNome, Type tipoPatch, string prefixNome)
        {
            try
            {
                var mi = AccessTools.Method(tipoAlvo, metodoNome);
                if (mi == null)
                {
                    log.LogError("[PATCH FALHOU] " + nome + " - metodo nao encontrado");
                    return;
                }
                var pi = AccessTools.Method(tipoPatch, prefixNome);
                if (pi == null)
                {
                    log.LogError("[PATCH FALHOU] " + nome + " - prefix nao encontrado");
                    return;
                }
                h.Patch(mi, prefix: new HarmonyMethod(pi));
                log.LogInfo("[PATCH OK] " + nome);
            }
            catch (Exception e)
            {
                log.LogError("[PATCH ERRO] " + nome + " - " + e.Message);
            }
        }

        private static void PatcherTentar(Harmony h, ManualLogSource log, string nome,
            Type tipoAlvo, string metodoNome, Type tipoPatch, string postfixNome)
        {
            try
            {
                var mi = AccessTools.Method(tipoAlvo, metodoNome);
                if (mi == null)
                {
                    log.LogError("[PATCH FALHOU] " + nome + " - metodo nao encontrado");
                    return;
                }
                var pi = AccessTools.Method(tipoPatch, postfixNome);
                if (pi == null)
                {
                    log.LogError("[PATCH FALHOU] " + nome + " - postfix nao encontrado");
                    return;
                }
                h.Patch(mi, postfix: new HarmonyMethod(pi));
                log.LogInfo("[PATCH OK] " + nome);
            }
            catch (Exception e)
            {
                log.LogError("[PATCH ERRO] " + nome + " - " + e.Message);
            }
        }
    }
}