using BepInEx.Logging;
using HarmonyLib;

namespace PackDoTio
{
    // MELHORIA 1 - botao +10 pontos de atributo
    //
    // Classes confirmadas no metadata v0.48:
    //   JadeCharacterPanels.spendButtons : Button[]   (os botoes de +1)
    //   JadeCharacterPanels.StageAttributePoint @ 0x18043dd00  (adiciona 1 ponto ao rascunho)
    //   JadeCharacterPanels.RefreshAttributeButtons @ 0x18043c360
    //   JadeCharacterPanels.RefreshAttributePreview @ 0x18043c8c0
    //   SimpleMove.CmdCommitAttributes @ 0x1804ad530  (so no Confirmar)
    //
    // TODO apos a atualizacao:
    //   1. No Postfix abaixo, clonar spendButtons[0] e colar ao lado.
    //   2. Trocar o texto do botao clonado para "+10".
    //   3. No clique, chamar StageAttributePoint 10 vezes e depois RefreshAttributeButtons/Preview.
    //   4. NAO chamar CmdCommitAttributes a cada ponto (evita 800 requisicoes).
    //   5. Ler a quantidade por clique do config.json (padrao 10).
    public static class AttributePlusTenModule
    {
        private static ManualLogSource log;

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            log.LogInfo("[+10] modulo carregado");
        }

        [HarmonyPatch(typeof(JadeCharacterPanels), "InitializeAttributeActions")]
        public static class Patch
        {
            private static int n = 0;
            static void Postfix(JadeCharacterPanels __instance)
            {
                if (n++ < 5)
                    System.IO.File.AppendAllText(@"G:\JADE\mods\pack-do-tio\debug.txt",
                        System.DateTime.Now.ToString("HH:mm:ss") + " ATRIBUTOS TICK\n");
                // TODO: criar o botao +10 aqui.
                // referencia: __instance.spendButtons, __instance.StageAttributePoint
            }
        }
    }
}
