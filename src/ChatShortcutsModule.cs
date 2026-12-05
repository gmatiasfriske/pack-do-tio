using System;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.Runtime;
using TMPro;

namespace PackDoTio
{
    /// <summary>
    /// Atalhos de chat por simbolo:
    ///   ! Nome msg  -> /w Nome msg   (privado, canal 2)
    ///   @ msg       -> = msg         (grupo, canal 1)
    ///   $ msg / # msg -> @ msg       (global, canal 0)
    ///   /w, /pm, /whisper -> ! Nome  (comandos nativos viram o formato do mod)
    ///
    /// A persistencia do simbolo/canal e feita pelo ChatModule.CursorPatch no OpenChat.
    /// </summary>
    public static class ChatShortcutsModule
    {
        private static string manter = null;
        private static string ultimoSimbolo = null; // null = global (sem simbolo)
        private static int canalGlobal = 0;  // v0.53: global = 0
        private static int canalPrivado = 2;  // v0.53: privado = 2
        private static int canalGrupo = 1;   // v0.53: grupo = 1
        private static int ultimoCanal = -1;
        private static bool descobrirCanal = false;
        private static bool enviando = false;
        private static bool foiGlobal = false;
        private static bool forcarGlobal = false;
        private static bool forcarPrivado = false;
        private static bool foiPrivado = false;
        private static long ultimaAcao = 0;
        private static int offInput = -1;
        private static MethodInfo setSemEvento;

        public static int CanalPersistente { get { return ultimoCanal; } }

        private static int offCanal = -1;

        public static int LerCanal(JadeClientUI inst)
        {
            try
            {
                if (offCanal < 0) offCanal = Native.Offset(typeof(JadeClientUI), "chatChannel");
                if (offCanal < 0) return -1;
                return Native.ReadInt(inst.Pointer, offCanal);
            }
            catch { return -1; }
        }

        public static void DefinirCanal(JadeClientUI inst, int canal)
        {
            try
            {
                if (offCanal < 0) offCanal = Native.Offset(typeof(JadeClientUI), "chatChannel");
                if (offCanal >= 0) Native.WriteInt(inst.Pointer, offCanal, canal);
            }
            catch { }
        }

        // chamado pelo seletor de contatos quando o usuario troca de destinatario
        public static void DefinirDestinatario(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return;
            ultimoSimbolo = "! " + nome + " ";
            ultimoCanal = canalPrivado;
        }

        private static void Dbg(string s) { MinimapZoomModule.Dbg("[Atalhos] " + s); }

        // ============ HELPERS ============

        private static string ExtrairNome(string t)
        {
            if (t == null) return null;
            if (t.StartsWith("! ", StringComparison.Ordinal))
            {
                int fim = t.IndexOf(' ', 2);
                if (fim < 0) return null;
                string n = t.Substring(2, fim - 2).Trim();
                return n.Length > 0 ? n : null;
            }
            string[] nat = { "/whisper ", "/w ", "/pm " };
            foreach (var p in nat)
            {
                if (!t.StartsWith(p, StringComparison.OrdinalIgnoreCase)) continue;
                int fim = t.IndexOf(' ', p.Length);
                if (fim < 0) return null;
                string n = t.Substring(p.Length, fim - p.Length).Trim();
                return n.Length > 0 ? n : null;
            }
            return null;
        }

        private static bool EhComandoNativo(string t)
        {
            if (t == null) return false;
            string[] nat = { "/whisper ", "/w ", "/pm " };
            foreach (var p in nat)
                if (t.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Traducao usada no EditChat: nativo -> mod
        private static string Traduzir(string t)
        {
            if (string.IsNullOrEmpty(t)) return null;
            if (t.StartsWith("! ", StringComparison.Ordinal)) return "/w " + t.Substring(2);
            string[] nat = { "/whisper ", "/w ", "/pm " };
            foreach (var p in nat)
                if (t.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                    return "! " + t.Substring(p.Length);
            if (t.StartsWith("@ ", StringComparison.Ordinal)) return "= " + t.Substring(2);
            if (t.StartsWith("$ ", StringComparison.Ordinal)) return "@ " + t.Substring(2);
            if (t.StartsWith("# ", StringComparison.Ordinal)) return "@ " + t.Substring(2);
            return null;
        }

        // Traducao usada no SendChat: somente simbolos do mod -> formato do jogo
        private static string TraduzirMod(string t)
        {
            if (string.IsNullOrEmpty(t)) return null;
            if (t.StartsWith("! ", StringComparison.Ordinal)) return "/w " + t.Substring(2);
            if (t.StartsWith("@ ", StringComparison.Ordinal)) return "= " + t.Substring(2);
            if (t.StartsWith("$ ", StringComparison.Ordinal)) return "@ " + t.Substring(2);
            if (t.StartsWith("# ", StringComparison.Ordinal)) return "@ " + t.Substring(2);
            return null;
        }

        // Prefixo que deve continuar VISIVEL no campo (global fica sem nada)
        private static string PrefixoVisivel(string t)
        {
            if (string.IsNullOrEmpty(t)) return null;
            if (t.StartsWith("@ ", StringComparison.Ordinal)) return "@ ";
            string n = ExtrairNome(t);
            if (n != null) return "! " + n + " ";
            return null;
        }

        private static bool Suprimido()
        {
            return ultimaAcao > 0 &&
                   (DateTime.UtcNow.Ticks - ultimaAcao) < TimeSpan.TicksPerMillisecond * 200;
        }

        private static TMP_InputField ObterInput(JadeClientUI inst)
        {
            try
            {
                if (offInput < 0) offInput = Native.Offset(typeof(JadeClientUI), "chatInput");
                if (offInput < 0) return null;
                IntPtr p = Native.ReadRef(inst.Pointer, offInput);
                if (p == IntPtr.Zero) return null;
                var ob = Il2CppObjectPool.Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(p);
                if (ob == null) return null;
                var inp = ob as TMP_InputField;
                if (inp == null) { try { inp = ob.Cast<TMP_InputField>(); } catch { } }
                return inp;
            }
            catch { return null; }
        }

        internal static void SetSemEvento(TMP_InputField input, string texto)
        {
            try
            {
                if (setSemEvento == null)
                    setSemEvento = typeof(TMP_InputField).GetMethod("SetTextWithoutNotify",
                        BindingFlags.Public | BindingFlags.Instance);
                if (setSemEvento != null) setSemEvento.Invoke(input, new object[] { texto });
                else input.text = texto;
                input.caretPosition = texto == null ? 0 : texto.Length;
                input.MoveTextEnd(false);
            }
            catch
            {
                try { input.text = texto; input.caretPosition = texto == null ? 0 : texto.Length; }
                catch { }
            }
        }

        // Converter draft do jogo (que ele cria ao abrir) para formato do mod
        internal static string ConverterDraftParaMod(string t)
        {
            if (string.IsNullOrEmpty(t)) return t;
            if (t.StartsWith("/w ", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("/pm ", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("/whisper ", StringComparison.OrdinalIgnoreCase))
            {
                string nome = ExtrairNome(t);
                if (nome != null)
                {
                    int inicioMsg = t.IndexOf(' ', t.IndexOf(' ') + 1);
                    string msg = inicioMsg < 0 ? "" : t.Substring(inicioMsg + 1);
                    return "! " + nome + " " + msg;
                }
            }
            if (t.StartsWith("= ", StringComparison.Ordinal)) return "@ " + t.Substring(2);
            if (t.StartsWith("@ ", StringComparison.Ordinal)) return "";
            return t;
        }

        // Preparar o texto no momento de ABRIR o chat (chamado pelo ChatModule.CursorPatch)
        internal static string PrepararTextoAoAbrir(string txt, int canal)
        {
            string mod = ConverterDraftParaMod(txt);
            if (mod != txt) return mod;

            // campo vazio: colocar o simbolo do canal
            if (string.IsNullOrEmpty(txt))
            {
                if (canal == canalGrupo) return "@ ";
                if (canal == canalPrivado && !string.IsNullOrEmpty(ultimoSimbolo)) return ultimoSimbolo;
            }
            return txt;
        }

        // ============ PATCHES ============

        [HarmonyPatch(typeof(JadeClientUI), "EditChat")]
        public static class PatchEdit
        {
            static void Prefix(JadeClientUI __instance, ref string __0)
            {
                try
                {
                    string t = __0;
                    forcarGlobal = false;

                    if (enviando)
                    {
                        enviando = false;
                        if (string.IsNullOrEmpty(t)) return;
                    }

                    manter = PrefixoVisivel(t);
                    if (manter != null) ultimoSimbolo = manter;
                    descobrirCanal = false;
                    foiGlobal = false;
                    forcarPrivado = EhComandoNativo(t);
                    foiPrivado = t.StartsWith("! ", StringComparison.Ordinal);

                    string trad = Traduzir(t);
                    if (trad != null)
                    {
                        if (t.StartsWith("! ", StringComparison.Ordinal) || EhComandoNativo(t))
                            WhisperContactsModule.Destinatario(ExtrairNome(t));
                        if (t.StartsWith("$ ", StringComparison.Ordinal) ||
                            t.StartsWith("# ", StringComparison.Ordinal))
                        {
                            descobrirCanal = true;
                            foiGlobal = true;
                            ultimoSimbolo = null;
                        }
                        __0 = trad;
                        Dbg("edit '" + t + "' -> '" + trad + "'");
                    }
                    else if (string.IsNullOrEmpty(t) ||
                             !(t.StartsWith("! ", StringComparison.Ordinal) ||
                               t.StartsWith("@ ", StringComparison.Ordinal) ||
                               t.StartsWith("$ ", StringComparison.Ordinal) ||
                               t.StartsWith("# ", StringComparison.Ordinal) ||
                               t.StartsWith("/w ", StringComparison.Ordinal) ||
                               t.StartsWith("= ", StringComparison.Ordinal)))
                    {
                        ultimoSimbolo = null;
                        forcarGlobal = true;
                        ultimoCanal = canalGlobal;
                    }
                }
                catch { }
            }

            static void Postfix(JadeClientUI __instance)
            {
                try
                {
                    if (Suprimido()) return;

                    if (forcarPrivado)
                    {
                        DefinirCanal(__instance, canalPrivado);
                        ultimoCanal = canalPrivado;
                        Dbg("comando nativo -> privado (" + canalPrivado + ")");
                    }
                    else if (forcarGlobal)
                    {
                        DefinirCanal(__instance, canalGlobal);
                        ultimoCanal = canalGlobal;
                        Dbg("sem simbolo -> global (" + canalGlobal + ")");
                    }
                    else if (descobrirCanal)
                    {
                        canalGlobal = LerCanal(__instance);
                        ultimoCanal = canalGlobal;
                        Dbg("canal global detectado = " + canalGlobal);
                    }
                    else if (manter != null)
                    {
                        ultimoCanal = LerCanal(__instance);
                        Dbg("canal lembrado = " + ultimoCanal + " simbolo='" + manter + "'");
                    }

                    // Recolocar o simbolo se o jogo limpou o campo
                    if (!forcarPrivado && !forcarGlobal)
                    {
                        var input = ObterInput(__instance);
                        if (input != null)
                        {
                            string txt = input.text ?? "";
                            int canalAtual = LerCanal(__instance);
                            string simboloEsperado = canalAtual == canalGrupo ? "@ "
                                : canalAtual == canalPrivado && ultimoSimbolo != null ? "! " : "";
                            if (!string.IsNullOrEmpty(simboloEsperado) &&
                                !txt.StartsWith(simboloEsperado, StringComparison.Ordinal) &&
                                !(txt.StartsWith("/w ", StringComparison.OrdinalIgnoreCase) ||
                                  txt.StartsWith("/pm ", StringComparison.OrdinalIgnoreCase) ||
                                  txt.StartsWith("/whisper ", StringComparison.OrdinalIgnoreCase) ||
                                  txt.StartsWith("= ", StringComparison.Ordinal)))
                            {
                                string novo = simboloEsperado == "! " && txt.Length > 0
                                    ? "! " + txt : simboloEsperado + txt;
                                SetSemEvento(input, novo);
                                Dbg("simbolo restaurado: '" + novo + "' canal=" + canalAtual);
                            }
                        }
                    }
                }
                catch (Exception e) { Dbg("ERRO postfix: " + e.Message); }
            }
        }

        [HarmonyPatch(typeof(JadeClientUI), "SendChat")]
        public static class PatchSend
        {
            static void Prefix(JadeClientUI __instance, ref string __0)
            {
                try
                {
                    string t = __0;
                    if (string.IsNullOrWhiteSpace(t)) return;
                    enviando = true;
                    ultimaAcao = DateTime.UtcNow.Ticks;

                    string trad = TraduzirMod(t);
                    if (trad != null)
                    {
                        if (t.StartsWith("@ ", StringComparison.Ordinal))
                        {
                            DefinirCanal(__instance, canalGrupo);
                            ultimoCanal = canalGrupo;
                        }
                        else if (t.StartsWith("! ", StringComparison.Ordinal))
                        {
                            DefinirCanal(__instance, canalPrivado);
                            ultimoCanal = canalPrivado;
                            WhisperContactsModule.RegistrarEnvio(ExtrairNome(t));
                        }
                        else
                        {
                            DefinirCanal(__instance, canalGlobal);
                            ultimoCanal = canalGlobal;
                        }
                        ultimoSimbolo = PrefixoVisivel(t);
                        Dbg("envio '" + t + "' -> '" + trad + "' canal=" + ultimoCanal);
                        __0 = trad;
                    }
                    else if (EhComandoNativo(t))
                    {
                        DefinirCanal(__instance, canalPrivado);
                        ultimoCanal = canalPrivado;
                        WhisperContactsModule.RegistrarEnvio(ExtrairNome(t));
                        Dbg("envio nativo -> privado (" + canalPrivado + ")");
                    }
                    else
                    {
                        DefinirCanal(__instance, canalGlobal);
                        ultimoCanal = canalGlobal;
                        ultimoSimbolo = null;
                        Dbg("envio sem simbolo -> global (" + canalGlobal + ")");
                    }
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(JadeClientUI), "CloseChat")]
        public static class PatchCloseChat
        {
            static void Prefix(JadeClientUI __instance)
            {
                try
                {
                    int canalAtual = LerCanal(__instance);
                    if (canalAtual >= 0)
                    {
                        ultimoCanal = canalAtual;
                        Dbg("CloseChat: canal salvo = " + canalAtual);
                    }
                    WhisperContactsModule.ChatAberto(false);
                }
                catch { }
            }
        }

        // O jogador clicou em "Whisper" no painel de amigos: o jogo preenche o draft
        // direto, sem passar pelo EditChat. Registramos o destinatario e convertemos.
        [HarmonyPatch(typeof(JadeClientUI), "BeginWhisper")]
        public static class PatchBeginWhisper
        {
            static void Postfix(JadeClientUI __instance, string __0)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(__0)) return;
                    DefinirDestinatario(__0);
                    DefinirCanal(__instance, canalPrivado);
                    WhisperContactsModule.RegistrarEnvio(__0);

                    var input = ObterInput(__instance);
                    if (input != null)
                    {
                        string txt = input.text ?? "";
                        string novo = ConverterDraftParaMod(txt);
                        if (novo != txt)
                        {
                            SetSemEvento(input, novo);
                            input.caretPosition = novo.Length;
                            input.MoveTextEnd(false);
                        }
                    }
                    Dbg("BeginWhisper: '" + __0 + "'");
                }
                catch (Exception e) { Dbg("ERRO BeginWhisper: " + e.Message); }
            }
        }
        // O servidor avisa quando o destinatario do whisper nao existe/esta offline.
        [HarmonyPatch(typeof(PlayerChat), "AddSystemLog")]
        public static class PatchSystemLog
        {
            static void Postfix(string __0)
            {
                try
                {
                    if (string.IsNullOrEmpty(__0)) return;
                    if (__0.IndexOf("offline or was not found", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        __0.IndexOf("is not online", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Dbg("servidor recusou whisper: '" + __0 + "'");
                        WhisperContactsModule.RemoverInvalido();
                    }
                }
                catch { }
            }
        }
    }
}