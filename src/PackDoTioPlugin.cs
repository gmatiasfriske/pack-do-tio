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
    [BepInPlugin("com.tio.pack", "Pack do Tio", "0.1.0")]
    public class PackDoTioPlugin : BasePlugin
    {
        public override void Load()
        {
            Log.LogInfo("Pack do Tio v0.1.0 carregado.");

            MinimapZoomModule.Init(Log);
            AttributePlusTenModule.Init(Log);
            TargetHealthBarModule.Init(Log);
            InventoryOrganizerModule.Init(Log);

            var h = new Harmony("com.tio.pack");

            // Patch manual INDIVIDUAL - cada um com seu proprio try/catch
            // Assim um patch ruim nao aborta os outros.
            PatcherTentar(h, Log, "JadeMapPanel.BeforeRender", typeof(JadeMapPanel), "BeforeRender",
                typeof(MinimapZoomModule.MapUpdatePatch), "Postfix");
            PatcherTentar(h, Log, "JadeMapPanel.AfterRender", typeof(JadeMapPanel), "AfterRender",
                typeof(MinimapZoomModule.AfterRenderPatch), "Postfix");
            PatcherTentar(h, Log, "JadeMapPanel.Awake", typeof(JadeMapPanel), "Awake",
                typeof(MinimapZoomModule.PlayerStartPatch), "Postfix");
            PatcherTentar(h, Log, "SimpleMove.Start", typeof(SimpleMove), "Start",
                typeof(TargetHealthBarModule.Patch), "Postfix");
            PatcherTentar(h, Log, "JadeCharacterPanels.InitializeAttributeActions",
                typeof(JadeCharacterPanels), "InitializeAttributeActions",
                typeof(AttributePlusTenModule.Patch), "Postfix");
            PatcherTentar(h, Log, "JadeInventoryPanel.Draw",
                typeof(JadeInventoryPanel), "Draw",
                typeof(InventoryOrganizerModule.Patch), "Postfix");

            Log.LogInfo("PatchLoad concluido.");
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