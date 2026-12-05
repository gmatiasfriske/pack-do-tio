using BepInEx.Logging;
using HarmonyLib;

namespace PackDoTio
{
    // MELHORIA 2 - barra de vida do mob atacado, fixa na tela e movivel
    //
    // Classes confirmadas no metadata v0.48:
    //   SimpleMove.get_CombatTarget @ 0x1804f86d0
    //   EnemyHealth.get_CurrentHP @ 0x18042c450
    //   EnemyHealth.get_MaxHP @ 0x18042c8e0
    //   EnemyHealth.get_DisplayName @ 0x18042c5f0
    //   EnemyHealth.get_Level @ 0x18042c800
    //   EnemyHealthView ja existe, mas a barra fica presa ao modelo 3D
    //
    // TODO apos a atualizacao:
    //   1. Ler CombatTarget do jogador local cada frame.
    //   2. Pegar o EnemyHealth do alvo e ler CurrentHP / MaxHP / DisplayName.
    //   3. Desenhar HUD proprio (IMGUI ou uGUI), separado da barra 3D.
    //   4. Sem alvo ou CurrentHP <= 0: barra continua, mas sem nome e sem numero.
    //   5. Posicao arrastavel com o mouse; salvar X/Y no config.json (padrao: centro da tela).
    public static class TargetHealthBarModule
    {
        private static ManualLogSource log;

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            log.LogInfo("[TargetBar] modulo carregado");
        }

        [HarmonyPatch(typeof(SimpleMove), "Start")]
        public static class Patch
        {
            private static int n = 0;
            static void Postfix(SimpleMove __instance)
            {
                if (n++ < 5)
                    System.IO.File.AppendAllText(@"G:\JADE\mods\pack-do-tio\debug.txt",
                        System.DateTime.Now.ToString("HH:mm:ss") + " PLAYER START\n");
                // TODO: ler alvo e desenhar barra.
                // referencia: __instance.CombatTarget, EnemyHealth.CurrentHP/MaxHP/DisplayName
            }
        }
    }
}
