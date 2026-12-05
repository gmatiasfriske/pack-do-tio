using BepInEx.Logging;
using HarmonyLib;

namespace PackDoTio
{
    // MELHORIA 3 - botao Organizar o inventario (juntar iguais + compactar)
    //
    // Tipo confirmado: inventario TETRIS. Itens ocupam WxH celulas.
    //   ItemStack.cell : int               (celula inicial)
    //   JadeItemData.inventoryWidth/Height (tamanho do item)
    //   JadeInventoryView.cells : Button[], cellSize, cellSpacing
    //   JadeInventoryItemView.OnBeginDrag/OnDrag/OnEndDrag/OnDrop
    //   JadeInventoryPanel.RequestAction @ 0x18046dde0 (cell, destination, requirePrediction, fromPotionHud)
    //   SimpleMove.CmdInventoryAction @ 0x1804ad9e0 (revision, cell, destination, actionId)
    //   SimpleMove.TryApplyInventoryAction @ 0x1804e1890 (revision, cell, destination)
    //
    // TODO apos a atualizacao:
    //   1. Botao "Organizar" no painel do inventario.
    //   2. Ler InventoryView (ItemStack[]), agrupar por id e ordenar.
    //   3. Recalcular posicoes compactas usando inventoryWidth/Height de cada item (sem buracos).
    //   4. Gerar lista de movimentos cell -> destination.
    //   5. Enviar movimentos espacados, respeitando get_CanRequestAction / nextActionAt.
    //   6. Acompanhar InventoryRevision / LastInventoryActionResponse para confirmar.
    public static class InventoryOrganizerModule
    {
        private static ManualLogSource log;

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            log.LogInfo("[Organizer] modulo carregado");
        }

        [HarmonyPatch(typeof(JadeInventoryPanel), "Draw")]
        public static class Patch
        {
            private static int n = 0;
            static void Postfix(JadeInventoryPanel __instance)
            {
                if (n++ < 5)
                    System.IO.File.AppendAllText(@"G:\JADE\mods\pack-do-tio\debug.txt",
                        System.DateTime.Now.ToString("HH:mm:ss") + " INVENTARIO TICK\n");
                // TODO: desenhar botao e executar algoritmo de empacotamento.
                // referencia: __instance.view, __instance.player.InventoryView,
                //             JadeItemData.inventoryWidth/inventoryHeight,
                //             __instance.RequestAction
            }
        }
    }
}
