// Installateur du mod « Quiz des tâches » pour Among Us (Steam).
// Compilé par le csc de .NET Framework 4 fourni avec Windows (C# 5 : pas d'interpolation ni de « ?. ») :
// aucun runtime à installer chez le joueur. Voir construire.ps1.
//
// Ce qu'il fait :
//   Installer   : trouve le jeu dans les bibliothèques Steam, vérifie sa version, pose BepInEx (embarqué,
//                 licence LGPL jointe) si le jeu ne l'a pas déjà, puis le mod dans BepInEx\plugins.
//   Désinstaller: retire le mod et sa config ; retire BepInEx seulement si c'est cet installateur qui l'a posé
//                 (fichier témoin BepInEx\quiz-des-taches.txt), pour ne jamais casser les autres mods du joueur.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QuizDesTaches
{
    static class Programme
    {
        public const string VersionDuMod = "0.6.3";
        public const string VersionDuJeuVisee = "2026.12.1";

#if !TESTS
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Relancé en administrateur pour une action précise : « --installer <dossier> --eleve » ou
            // « --desinstaller <dossier> --eleve ». Ce processus-là ne se relance jamais (pas de boucle) et
            // rend son résultat au parent par son code de sortie : 0 réussi, 1 annulé, 2 échec.
            if (args.Length == 3 && args[2] == "--eleve" && (args[0] == "--installer" || args[0] == "--desinstaller"))
            {
                int code;
                Actions.Executer(args[0] == "--installer", args[1], null, true, out code);
                Environment.Exit(code);
            }
            Application.Run(new Fenetre());
        }
#endif
    }

#if !TESTS
    static class Couleurs
    {
        public static readonly Color Nuit = Color.FromArgb(0x08, 0x08, 0x17);
        public static readonly Color Surface = Color.FromArgb(0x11, 0x11, 0x26);
        public static readonly Color Electrique = Color.FromArgb(0x25, 0x63, 0xeb);
        public static readonly Color Cyan = Color.FromArgb(0x22, 0xd3, 0xee);
        public static readonly Color Gris = Color.FromArgb(0x8b, 0x8b, 0xae);
    }

    class Fenetre : Form
    {
        readonly Label etat = new Label();
        readonly Label dossierAffiche = new Label();
        string tagMiseAJour;
        string dossierDuJeu;

        readonly Func<string, string> chercherMiseAJour;
        internal bool VerificationMiseAJourTerminee { get; private set; }

        public Fenetre() : this(MiseAJour.Chercher, Jeu.Trouver) { }

        internal Fenetre(Func<string, string> chercher, Func<string> trouverJeu)
        {
            chercherMiseAJour = chercher;
            Text = "Quiz des tâches — installateur";
            ClientSize = new Size(560, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Couleurs.Nuit;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 10f);

            var titre = new Label { Text = "Quiz des tâches", Font = new Font("Segoe UI", 20f, FontStyle.Bold), AutoSize = true, Location = new Point(28, 22) };
            var sousTitre = new Label
            {
                Text = "Un mod pour Among Us : une question de culture générale à chaque tâche.",
                ForeColor = Couleurs.Gris, AutoSize = false, Size = new Size(504, 24), Location = new Point(30, 66)
            };

            dossierAffiche.AutoSize = false;
            dossierAffiche.Size = new Size(504, 40);
            dossierAffiche.Location = new Point(30, 104);
            dossierAffiche.ForeColor = Couleurs.Cyan;

            var changer = new LinkLabel { Text = "Choisir un autre dossier du jeu…", AutoSize = true, Location = new Point(30, 146), LinkColor = Couleurs.Gris, ActiveLinkColor = Color.White };
            changer.LinkClicked += delegate { ChoisirLeDossier(); };

            var installer = Bouton("Installer", Couleurs.Electrique, new Point(30, 190));
            installer.Size = new Size(240, 52);
            installer.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            installer.Click += delegate { Lancer(true); };

            var desinstaller = Bouton("Désinstaller", Couleurs.Surface, new Point(290, 190));
            desinstaller.Size = new Size(240, 52);
            desinstaller.Click += delegate { Lancer(false); };

            etat.AutoSize = false;
            etat.Size = new Size(504, 64);
            etat.Location = new Point(30, 256);

            var miseAJour = Bouton("Voir la mise à jour", Couleurs.Surface, new Point(30, 316));
            miseAJour.Size = new Size(165, 32);
            miseAJour.Visible = false;
            miseAJour.Click += delegate { OuvrirMiseAJour(); };
            var indicationMiseAJour = new Label
            {
                Visible = false, AutoSize = true, ForeColor = Couleurs.Gris, Location = new Point(207, 323)
            };

            var mention = new Label
            {
                Text = "Mod non officiel et gratuit. This mod is not affiliated with Among Us or Innersloth LLC, and the content "
                     + "contained therein is not endorsed or otherwise sponsored by Innersloth LLC. Inclut BepInEx (licence LGPL-2.1).",
                ForeColor = Couleurs.Gris, Font = new Font("Segoe UI", 8f), AutoSize = false, Size = new Size(504, 48), Location = new Point(30, 364)
            };

            Controls.AddRange(new Control[] { titre, sousTitre, dossierAffiche, changer, installer, desinstaller, etat, miseAJour, indicationMiseAJour, mention });

            dossierDuJeu = trouverJeu();
            AfficherLeDossier();
            Shown += delegate { VerifierMiseAJour(miseAJour, indicationMiseAJour); };
        }

        void VerifierMiseAJour(Button bouton, Label indication)
        {
            var verification = new BackgroundWorker();
            verification.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                e.Result = chercherMiseAJour(Programme.VersionDuMod);
            };
            verification.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
            {
                verification.Dispose();
                VerificationMiseAJourTerminee = true;
                // Hors ligne, limitation GitHub, JSON invalide ou formulaire fermé : l’installateur reste utilisable.
                if (IsDisposed || Disposing || e.Error != null || e.Cancelled) return;
                tagMiseAJour = e.Result as string;
                if (tagMiseAJour == null) return;
                indication.Text = tagMiseAJour + " disponible · ouvre la page GitHub officielle";
                indication.Visible = bouton.Visible = true;
            };
            verification.RunWorkerAsync();
        }

        void OuvrirMiseAJour()
        {
            string adresse = MiseAJour.PageOfficielle(tagMiseAJour);
            if (adresse == null) return;
            try
            {
                // Ouvre uniquement le navigateur : ni téléchargement, ni lancement du nouvel EXE.
                using (Process.Start(new ProcessStartInfo(adresse) { UseShellExecute = true })) { }
            }
            catch (Win32Exception)
            {
                etat.Text = "Impossible d’ouvrir GitHub depuis l’installateur.";
            }
            catch (InvalidOperationException)
            {
                etat.Text = "Impossible d’ouvrir GitHub depuis l’installateur.";
            }
        }

        static Button Bouton(string texte, Color fond, Point position)
        {
            var b = new Button { Text = texte, Location = position, BackColor = fond, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Couleurs.Electrique;
            return b;
        }

        void AfficherLeDossier()
        {
            if (dossierDuJeu == null)
            {
                dossierAffiche.Text = "Among Us introuvable dans tes bibliothèques Steam.\nClique sur « Choisir un autre dossier du jeu ».";
                dossierAffiche.ForeColor = Color.FromArgb(0xf4, 0x72, 0xb6);
                return;
            }
            dossierAffiche.ForeColor = Couleurs.Cyan;
            string version = Jeu.Version(dossierDuJeu);
            dossierAffiche.Text = "Jeu trouvé : " + dossierDuJeu + "\nVersion : " + (version ?? "inconnue")
                + (Installation.EstInstalle(dossierDuJeu) ? "   ·   mod déjà installé" : "");
        }

        void ChoisirLeDossier()
        {
            using (var choix = new FolderBrowserDialog { Description = "Choisis le dossier qui contient « Among Us.exe »" })
            {
                if (choix.ShowDialog(this) != DialogResult.OK) return;
                if (!File.Exists(Path.Combine(choix.SelectedPath, "Among Us.exe")))
                {
                    MessageBox.Show(this, "Ce dossier ne contient pas « Among Us.exe ».", "Dossier du jeu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                dossierDuJeu = choix.SelectedPath;
                AfficherLeDossier();
            }
        }

        void Lancer(bool installer)
        {
            if (dossierDuJeu == null) { ChoisirLeDossier(); if (dossierDuJeu == null) return; }
            Cursor = Cursors.WaitCursor;
            etat.ForeColor = Color.White;
            etat.Text = installer ? "Installation…" : "Désinstallation…";
            Refresh();
            int code;
            try { etat.Text = Actions.Executer(installer, dossierDuJeu, this, false, out code); }
            finally { Cursor = Cursors.Default; }
            AfficherLeDossier();
        }
    }

#endif

    static class Actions
    {
        // Renvoie le texte à afficher, et un code : 0 réussi, 1 annulé, 2 échec.
        // owner nul = relancé en administrateur : le résultat s'affiche dans une boîte de dialogue.
        public static string Executer(bool installer, string dossier, IWin32Window owner, bool dejaEleve, out int code)
        {
            string message;
            code = 2;
            try
            {
                if (Process.GetProcessesByName("Among Us").Length > 0)
                    message = "Ferme Among Us, puis recommence.";
                else if (!File.Exists(Path.Combine(dossier, "Among Us.exe")))
                    message = "« Among Us.exe » est introuvable dans ce dossier.";
                else if (!PeutEcrire(dossier))
                    message = dejaEleve
                        ? "Impossible d'écrire dans le dossier du jeu, même en administrateur (antivirus ? disque protégé ?)."
                        : RelancerEnAdministrateur(installer, dossier, out code);
                else
                {
                    var r = installer ? Installation.Installer(dossier, owner) : Installation.Desinstaller(dossier, owner);
                    message = r.Message;
                    code = r.Code;
                }
            }
            catch (UnauthorizedAccessException)
            {
                message = "Un fichier du jeu est bloqué (antivirus, ou Steam qui met le jeu à jour). Ferme Steam et réessaie.";
            }
            catch (IOException e)
            {
                message = e.Data.Contains("annonce") ? e.Message : "Un fichier du jeu est utilisé ou bloqué (antivirus, ou Steam qui met le jeu à jour). Ferme Steam et réessaie.";
            }
            catch (Exception e)
            {
                message = "Échec inattendu, à copier pour demander de l'aide : " + e.Message;
            }
            if (owner == null)
                MessageBox.Show(message, "Quiz des tâches", MessageBoxButtons.OK, code == 2 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            return message;
        }

        static bool PeutEcrire(string dossier)
        {
            try
            {
                string essai = Path.Combine(dossier, ".essai-quiz-des-taches");
                File.WriteAllText(essai, "");
                File.Delete(essai);
                return true;
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }

        static string RelancerEnAdministrateur(bool installer, string dossier, out int code)
        {
            var info = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location)
            {
                Arguments = (installer ? "--installer" : "--desinstaller") + " \"" + dossier.TrimEnd('\\') + "\" --eleve",
                Verb = "runas",
                UseShellExecute = true
            };
            try
            {
                using (var p = Process.Start(info))
                {
                    if (p == null) { code = 2; return "Impossible de relancer l'installateur en administrateur."; }
                    p.WaitForExit();
                    code = p.ExitCode;
                }
                if (code == 0) return "Terminé (avec les droits administrateur : le jeu est dans un dossier protégé de Windows).";
                if (code == 1) return "Annulé.";
                return "Échec : voir le message affiché par la fenêtre administrateur.";
            }
            catch (System.ComponentModel.Win32Exception)
            {
                code = 1;
                return "Annulé : Windows demande les droits administrateur pour écrire dans le dossier du jeu.";
            }
        }
    }

    static class Jeu
    {
        // Cherche « Among Us.exe » dans chaque bibliothèque Steam (registre + libraryfolders.vdf).
        public static string Trouver()
        {
            var bibliotheques = new List<string>();
            string steam = null;
            try
            {
                using (var cle = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    if (cle != null) steam = cle.GetValue("SteamPath") as string;
            }
            catch (Exception) { }
            if (string.IsNullOrEmpty(steam)) steam = @"C:\Program Files (x86)\Steam";
            steam = steam.Replace('/', '\\');
            bibliotheques.Add(steam);

            string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    bibliotheques.Add(m.Groups[1].Value.Replace(@"\\", @"\"));

            foreach (var b in bibliotheques)
            {
                string dossier = Path.Combine(b, @"steamapps\common\Among Us");
                if (File.Exists(Path.Combine(dossier, "Among Us.exe"))) return dossier;
            }
            return null;
        }

        // Le numéro de version du jeu est écrit en clair dans globalgamemanagers (ex. « 2026.12.1 ») ;
        // on écarte celui de Unity (« 2022.3.44f1 »), qui finit par une lettre.
        public static string Version(string dossier)
        {
            try
            {
                string f = Path.Combine(dossier, @"Among Us_Data\globalgamemanagers");
                if (!File.Exists(f)) return null;
                string texte = Encoding.ASCII.GetString(File.ReadAllBytes(f));
                var m = Regex.Match(texte, @"(?<![0-9.])(20\d\d\.\d{1,2}\.\d{1,2})(?![0-9a-z.])");
                return m.Success ? m.Groups[1].Value : null;
            }
            catch (Exception) { return null; }
        }
    }

    class Resultat
    {
        public string Message;
        public int Code; // 0 réussi, 1 annulé, 2 échec
        public Resultat(string message, int code) { Message = message; Code = code; }
    }

    static class Installation
    {
        const string Temoin = @"BepInEx/quiz-des-taches.txt";
        const string Dll = @"BepInEx/plugins/AmongQuiz.dll";
        const string Config = @"BepInEx/config/fr.amongquiz.cfg";
        // Ce que l'archive BepInEx pose à la racine du jeu : seuls ces noms sont retirés à la désinstallation.
        static readonly string[] FichiersBepInEx = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" };
        static readonly string[] DossiersBepInEx = { "BepInEx", "dotnet" };

        public static bool EstInstalle(string dossier)
        {
            return File.Exists(Path.Combine(dossier, Dll));
        }

        static bool BepInExComplet(string dossier)
        {
            return File.Exists(Path.Combine(dossier, "winhttp.dll")) && Directory.Exists(Path.Combine(dossier, @"BepInEx/core"));
        }

        // Un des éléments que l'archive poserait existe déjà (BepInEx incomplet, autre chargeur de mods…).
        static List<string> DejaPresents(string dossier)
        {
            var liste = new List<string>();
            foreach (var f in FichiersBepInEx) if (File.Exists(Path.Combine(dossier, f))) liste.Add(f);
            foreach (var d in DossiersBepInEx) if (Directory.Exists(Path.Combine(dossier, d))) liste.Add(d);
            return liste;
        }

        // Un retrait ne suit aucun point de réanalyse sous le dossier du jeu. Le dossier du jeu et ses
        // parents peuvent être des liens (bibliothèque Steam déplacée) : c'est l'emplacement choisi.
        // Cette vérification protège l'usage normal, pas un remplacement concurrent hostile.
        static bool SansReanalyse(string racine, string chemin)
        {
            racine = Path.GetFullPath(racine).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            for (string p = Path.GetFullPath(chemin); p != null && p != racine; p = Path.GetDirectoryName(p))
            {
                try
                {
                    if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return false;
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
            return true;
        }

        sealed class PlanRetrait
        {
            public bool Inconnu;
            public readonly List<string> Fichiers = new List<string>();
            public readonly List<string> Dossiers = new List<string>();
            public readonly Dictionary<string, string> Empreintes = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        // Ce que BepInEx be.793 écrit lui-même au lancement : noms exacts, sans sous-dossier.
        // Il efface déjà toutes les DLL d'interop et d'unity-libs quand il les régénère.
        static readonly string[] DossiersProduits = { "BepInEx/cache", "BepInEx/interop", "BepInEx/unity-libs" };
        static readonly Regex FichiersProduits = new Regex(
            @"^BepInEx/(config/BepInEx\.cfg|LogOutput(\.[0-9]+)?\.log|ErrorLog\.log|cache/[^/]+_typeloader\.dat"
            + @"|interop/([^/]+\.dll|assembly-hash\.txt|MethodAddressToToken\.db|MethodXrefScanCache\.db)"
            + @"|unity-libs/([^/]+\.dll|[0-9]+\.[0-9]+\.[0-9]+\.zip))\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Les chemins de l'archive et leurs parents, les éléments posés par le mod et, si le témoin dit
        // que cet installateur a posé le chargeur, ce que BepInEx a produit.
        // Dans le doute, conserver le chargeur entier.
        static PlanRetrait ExaminerRetrait(string dossier, bool chargeurPoseParNous)
        {
            string racine = Path.GetFullPath(dossier).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.IsNullOrEmpty(racine) || racine == Path.GetPathRoot(Path.GetFullPath(dossier)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) return null;
            var fichiers = new HashSet<string>(StringComparer.Ordinal);
            var dossiers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in DossiersBepInEx) dossiers.Add(Path.Combine(racine, d));

            Action<string, bool> ajouter = (relatif, estDossier) =>
            {
                string chemin = Path.GetFullPath(Path.Combine(racine, relatif)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string prefixe = racine.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!chemin.StartsWith(prefixe, StringComparison.Ordinal)) throw new IOException("Chemin d'archive inattendu.");
                if (estDossier) dossiers.Add(chemin);
                else fichiers.Add(chemin);
                for (string p = Path.GetDirectoryName(chemin); p != racine; p = Path.GetDirectoryName(p))
                    dossiers.Add(p);
            };
            using (var flux = Ressource("bepinex.zip"))
            using (var archive = new ZipArchive(flux, ZipArchiveMode.Read))
                foreach (var entree in archive.Entries)
                    ajouter(entree.FullName, string.IsNullOrEmpty(entree.Name));
            foreach (var f in new[] { Dll, Config, Temoin, @"BepInEx/LICENCE-BepInEx.txt" })
                ajouter(f, false);
            foreach (var d in new[] { @"BepInEx/plugins", @"BepInEx/config", @"BepInEx/patchers" })
                ajouter(d, true);

            var plan = new PlanRetrait();
            var aExaminer = new Stack<string>();
            // Les autres éléments du dossier du jeu ne sont jamais examinés ni retirés.
            foreach (var p in System.IO.Directory.GetFileSystemEntries(racine))
            {
                string nom = Path.GetFileName(p);
                if (Array.Exists(FichiersBepInEx, f => string.Equals(f, nom, StringComparison.OrdinalIgnoreCase))
                    || Array.Exists(DossiersBepInEx, d => string.Equals(d, nom, StringComparison.OrdinalIgnoreCase)))
                    aExaminer.Push(p);
            }
            while (aExaminer.Count > 0)
            {
                string p = aExaminer.Pop();
                if (!SansReanalyse(racine, p)) return null;
                bool estDossier = (File.GetAttributes(p) & FileAttributes.Directory) != 0;
                if (estDossier)
                {
                    if (!dossiers.Contains(p) && !(chargeurPoseParNous && Array.Exists(DossiersProduits,
                        d => string.Equals(d, Relatif(racine, p), StringComparison.OrdinalIgnoreCase))))
                    { plan.Inconnu = true; continue; }
                    plan.Dossiers.Add(p);
                    foreach (var enfant in System.IO.Directory.GetFileSystemEntries(p))
                        aExaminer.Push(enfant);
                }
                else
                {
                    if (!fichiers.Contains(p) && !(chargeurPoseParNous && FichiersProduits.IsMatch(Relatif(racine, p))))
                    { plan.Inconnu = true; continue; }
                    string empreinte = EmpreinteRetrait(racine, p);
                    if (empreinte == null) throw new IOException("Fichier disparu pendant le contrôle.");
                    plan.Fichiers.Add(p);
                    plan.Empreintes.Add(p, empreinte);
                }
            }
            // Les dossiers sont retirés du plus profond au moins profond, uniquement vides.
            plan.Dossiers.Sort((a, b) => b.Length.CompareTo(a.Length));
            return plan;
        }

        static string Relatif(string racine, string chemin)
        {
            return chemin.Substring(racine.Length + 1).Replace('\\', '/');
        }

        static bool LicenceEncoreLaNotre(string dossier, bool poseCoupee)
        {
            string chemin = Path.Combine(dossier, @"BepInEx/LICENCE-BepInEx.txt");
            if (!File.Exists(chemin)) return true;
            using (var flux = Ressource("LICENCE-BepInEx.txt"))
            using (var tampon = new MemoryStream())
            {
                flux.CopyTo(tampon);
                byte[] notre = tampon.ToArray(), present = File.ReadAllBytes(chemin);
                if (present.Length > notre.Length || (!poseCoupee && present.Length != notre.Length)) return false;
                for (int i = 0; i < present.Length; i++)
                    if (present[i] != notre[i]) return false;
                return true;
            }
        }

        // Empreinte d'un fichier ordinaire, null seulement s'il est absent. Aucun lien suivi.
        internal static string EmpreinteRetrait(string racine, string fichier)
        {
            if (!SansReanalyse(racine, fichier)) throw new IOException("Point de réanalyse : retrait arrêté.");
            FileAttributes attributs;
            try { attributs = File.GetAttributes(fichier); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            if ((attributs & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new IOException("Type de fichier inattendu : retrait arrêté.");
            using (var flux = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(flux));
        }

        // La vérification est répétée immédiatement avant chaque suppression, pas seulement au début.
        // On ne prétend pas faire un compare-and-delete atomique face à une modification hostile.
#if TESTS
        // Injection de dérive dans les dossiers fictifs, absente de l'installateur distribué.
        internal static Action<string> AvantSuppressionVerifie;
#endif
        internal static void SupprimerVerifie(string racine, string fichier, string empreinte)
        {
#if TESTS
            if (AvantSuppressionVerifie != null) AvantSuppressionVerifie(fichier);
#endif
            if (!string.Equals(EmpreinteRetrait(racine, fichier), empreinte, StringComparison.Ordinal))
                throw new IOException("Un fichier a changé : retrait arrêté.");
            if (empreinte != null) File.Delete(fichier);
        }

        static bool MemesFichiers(PlanRetrait avant, PlanRetrait apres)
        {
            if (avant.Empreintes.Count != apres.Empreintes.Count) return false;
            foreach (var paire in avant.Empreintes)
            {
                string valeur;
                if (!apres.Empreintes.TryGetValue(paire.Key, out valeur) || valeur != paire.Value) return false;
            }
            return true;
        }

        // Si un autre programme a déjà créé un nouveau témoin, il lui appartient. Ne pas l'écraser.
        internal static bool RetablirTemoinAbsent(string racine, string temoin, byte[] contenu)
        {
            if (!SansReanalyse(racine, temoin)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(temoin));
            if (!SansReanalyse(racine, temoin)) return false;
            try
            {
                using (var flux = new FileStream(temoin, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    flux.Write(contenu, 0, contenu.Length);
                return true;
            }
            catch (IOException) { return false; }
        }

        static bool TemoinDitOui(string dossier)
        {
            string temoin = Path.Combine(dossier, Temoin);
            return File.Exists(temoin) && File.ReadAllText(temoin).Contains("bepinex_pose_par_installateur=oui");
        }

        // La pose de BepInEx a commencé mais pas fini : ses fichiers sont les nôtres, on peut les réécrire.
        static bool PoseInterrompue(string dossier)
        {
            string temoin = Path.Combine(dossier, Temoin);
            return File.Exists(temoin) && File.ReadAllText(temoin).Contains("pose=en_cours");
        }

        // Chaque fichier de l'archive présent dans le jeu est encore le nôtre : identique, ou, après une pose
        // coupée, un début de fichier. Sinon un autre outil est passé par là.
        static bool BepInExEncoreLeNotre(string dossier, bool poseCoupee)
        {
            using (var flux = Ressource("bepinex.zip"))
            using (var archive = new ZipArchive(flux, ZipArchiveMode.Read))
                foreach (var entree in archive.Entries)
                {
                    string cible = Path.Combine(dossier, entree.FullName);
                    if (string.IsNullOrEmpty(entree.Name) || !File.Exists(cible)) continue;
                    var tampon = new MemoryStream();
                    using (var source = entree.Open()) source.CopyTo(tampon);
                    byte[] notre = tampon.ToArray(), present = File.ReadAllBytes(cible);
                    if (present.Length > notre.Length || (!poseCoupee && present.Length != notre.Length)) return false;
                    for (int i = 0; i < present.Length; i++)
                        if (present[i] != notre[i]) return false;
                }
            return true;
        }

        static void EcrireTemoin(string dossier, bool bepinexParNous, bool enCours)
        {
            File.WriteAllText(Path.Combine(dossier, Temoin),
                "Installé par l'installateur « Quiz des tâches » " + Programme.VersionDuMod + "\r\n"
                + "bepinex_pose_par_installateur=" + (bepinexParNous ? "oui" : "non") + "\r\n"
                + (enCours ? "pose=en_cours\r\n" : ""));
        }

        static Stream Ressource(string nom)
        {
            var flux = Assembly.GetExecutingAssembly().GetManifestResourceStream(nom);
            if (flux == null) throw new Exception("fichier « " + nom + " » absent de l'installateur");
            return flux;
        }

        public static Resultat Installer(string dossier, IWin32Window owner)
        {
            string version = Jeu.Version(dossier);
            if (version != null && version != Programme.VersionDuJeuVisee)
            {
                var r = MessageBox.Show(owner,
                    "Ce mod a été fait pour Among Us " + Programme.VersionDuJeuVisee + ", ton jeu est en " + version
                    + ".\nIl risque de ne pas marcher. Installer quand même ?",
                    "Version du jeu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return new Resultat("Installation annulée.", 1);
            }

            bool bepinexParNous = TemoinDitOui(dossier);

            bool interrompue = PoseInterrompue(dossier);
            if (interrompue && !BepInExEncoreLeNotre(dossier, true))
                return new Resultat(
                    "Un autre outil a changé BepInEx depuis l'installation coupée, rien n'a été touché : "
                    + "clique sur « Désinstaller » (ce BepInEx sera gardé), puis réessaie.", 2);

            if (interrompue || !BepInExComplet(dossier))
            {
                // Jamais d'extraction par-dessus des fichiers qui ne sont pas les nôtres : on ne pourrait plus
                // les distinguer à la désinstallation.
                var presents = DejaPresents(dossier);
                if (!interrompue && presents.Count > 0)
                    return new Resultat(
                        "Une installation incomplète de BepInEx ou d'un autre outil de mods est déjà dans le dossier du jeu ("
                        + string.Join(", ", presents.ToArray()) + ").\nDans Steam : clic droit sur Among Us, Propriétés, "
                        + "Fichiers installés, « Vérifier l'intégrité des fichiers ». Supprime ensuite ces éléments seulement s'ils ne servent à aucun autre mod, puis réessaie.", 2);

                // Témoin écrit avant le premier fichier : une pose coupée se reprend et se désinstalle.
                Directory.CreateDirectory(Path.Combine(dossier, "BepInEx"));
                EcrireTemoin(dossier, true, true);

                using (var flux = Ressource("bepinex.zip"))
                using (var archive = new ZipArchive(flux, ZipArchiveMode.Read))
                {
                    string racine = Path.GetFullPath(dossier).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    foreach (var entree in archive.Entries)
                    {
                        string cible = Path.GetFullPath(Path.Combine(dossier, entree.FullName));
                        if (!cible.StartsWith(racine, StringComparison.OrdinalIgnoreCase)) continue; // jamais hors du dossier du jeu
                        if (string.IsNullOrEmpty(entree.Name)) { Directory.CreateDirectory(cible); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(cible));
                        entree.ExtractToFile(cible, interrompue);
                    }
                }
                using (var flux = Ressource("LICENCE-BepInEx.txt"))
                using (var sortie = File.Create(Path.Combine(dossier, @"BepInEx/LICENCE-BepInEx.txt")))
                    flux.CopyTo(sortie);
                bepinexParNous = true;
            }

            // Un BepInEx 5 (Mono) passe pour complet mais ne charge pas ce mod : ne rien annoncer de faux.
            if (!File.Exists(Path.Combine(dossier, "BepInEx/core/BepInEx.Unity.IL2CPP.dll")))
                return new Resultat(
                    "Le BepInEx déjà présent dans le jeu ne peut pas charger ce mod (il faut BepInEx 6 IL2CPP).\n"
                    + (EstInstalle(dossier)
                        ? "Le mod déjà là n'a pas été mis à jour et rien n'a été modifié."
                        : "Le mod n'a pas été installé et rien n'a été modifié."), 2);

            Directory.CreateDirectory(Path.Combine(dossier, @"BepInEx/plugins"));
            using (var flux = Ressource("AmongQuiz.dll"))
            using (var sortie = File.Create(Path.Combine(dossier, Dll)))
                flux.CopyTo(sortie);

            EcrireTemoin(dossier, bepinexParNous, false);

            return new Resultat("Installé ! Lance Among Us depuis Steam.\nLe premier lancement prend 1 à 2 minutes (BepInEx se prépare) : c'est normal.", 0);
        }

        // Les fichiers prévus, partis ou encore là, regroupés par nom à la racine du jeu (le mod à part).
        static string Bilan(string dossier, List<string> prevus)
        {
            var partis = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var restes = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var fichier in prevus)
            {
                string relatif = Relatif(dossier.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), fichier);
                string nom = Path.GetFileName(fichier);
                if (!string.Equals(nom, Path.GetFileName(Dll), StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(nom, Path.GetFileName(Config), StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(nom, Path.GetFileName(Temoin), StringComparison.OrdinalIgnoreCase))
                    nom = relatif.Split('/')[0];
                var groupe = File.Exists(fichier) ? restes : partis;
                int n;
                groupe.TryGetValue(nom, out n);
                groupe[nom] = n + 1;
            }
            return "Retiré : " + Liste(partis) + ".\nReste : " + Liste(restes) + ".";
        }

        static string Liste(SortedDictionary<string, int> groupes)
        {
            var noms = new List<string>();
            foreach (var g in groupes)
                noms.Add(g.Value > 1 ? g.Key + " (" + g.Value + " fichiers)" : g.Key);
            return noms.Count > 0 ? string.Join(", ", noms.ToArray()) : "aucun fichier (des dossiers peuvent rester)";
        }

        public static Resultat Desinstaller(string dossier, IWin32Window owner)
        {
            dossier = Path.GetFullPath(dossier);
            bool temoinDitOui = TemoinDitOui(dossier);
            var plan = ExaminerRetrait(dossier, temoinDitOui);
            if (plan == null) return new Resultat("Retrait refusé : un point de réanalyse a été trouvé. Rien n'a été touché.", 2);
            // Même en conservant le chargeur, ne jamais suivre un lien vers le mod, sa config ou le témoin.
            foreach (var f in new[] { Dll, Config, Temoin })
                if (!SansReanalyse(dossier, Path.Combine(dossier, f))) return new Resultat("Retrait refusé : chemin lié.", 2);

            if (!EstInstalle(dossier) && !temoinDitOui) return new Resultat("Le mod n'est pas installé dans ce dossier.", 1);

            // Le témoin ne suffit pas : les chemins et les octets doivent encore être les nôtres.
            bool poseCoupee = PoseInterrompue(dossier);
            bool autresMods = temoinDitOui && plan.Inconnu;
            bool retirerBepInEx = temoinDitOui && !plan.Inconnu
                && BepInExEncoreLeNotre(dossier, poseCoupee) && LicenceEncoreLaNotre(dossier, poseCoupee);

            var planAvant = plan;
            // Normalisés comme ceux du plan (séparateurs Windows), pour les reconnaître dans sa liste.
            var fichiersMod = new[] { Path.GetFullPath(Path.Combine(dossier, Dll)),
                Path.GetFullPath(Path.Combine(dossier, Config)), Path.GetFullPath(Path.Combine(dossier, Temoin)) };
            var empreintesMod = new string[fichiersMod.Length];
            for (int i = 0; i < fichiersMod.Length; i++)
                empreintesMod[i] = EmpreinteRetrait(dossier, fichiersMod[i]);

            string quoi = retirerBepInEx
                ? "Le mod et BepInEx (posé par cet installateur) vont être retirés : le jeu redevient comme à l'origine."
                : autresMods
                    ? "Le mod va être retiré. BepInEx est gardé : des éléments non identifiés sont présents."
                    : temoinDitOui
                        ? "Le mod va être retiré. BepInEx reste en place : ses fichiers ont changé."
                        : "Le mod va être retiré. BepInEx reste en place : il n'a pas été posé par cet installateur.";
            if (MessageBox.Show(owner, quoi + "\n\nContinuer ?", "Désinstaller", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return new Resultat("Désinstallation annulée.", 1);

            // La boîte de confirmation peut rester ouverte : recontrôler avant la première écriture.
            plan = ExaminerRetrait(dossier, temoinDitOui);
            if (plan == null) return new Resultat("Retrait refusé : chemin lié. Rien n'a été touché.", 2);
            foreach (var f in new[] { Dll, Config, Temoin })
                if (!SansReanalyse(dossier, Path.Combine(dossier, f))) return new Resultat("Retrait refusé : chemin lié.", 2);
            for (int i = 0; i < fichiersMod.Length; i++)
                if (EmpreinteRetrait(dossier, fichiersMod[i]) != empreintesMod[i])
                    return new Resultat("Retrait refusé : le mod a changé. Rien n'a été touché.", 2);
            if (retirerBepInEx && (plan.Inconnu || !MemesFichiers(planAvant, plan) || !TemoinDitOui(dossier)
                || PoseInterrompue(dossier) != poseCoupee
                || !BepInExEncoreLeNotre(dossier, poseCoupee) || !LicenceEncoreLaNotre(dossier, poseCoupee)))
                return new Resultat("Retrait refusé : le chargeur a changé. Relance la désinstallation.", 2);

            string temoin = Path.Combine(dossier, Temoin);
            byte[] contenuDuTemoin = retirerBepInEx ? File.ReadAllBytes(temoin) : null;
            if (retirerBepInEx)
            {
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    if (Convert.ToBase64String(sha.ComputeHash(contenuDuTemoin)) != empreintesMod[2])
                        return new Resultat("Retrait refusé : le témoin a changé. Rien n'a été touché.", 2);
            }

            // Ce qui doit partir, pour annoncer honnêtement un retrait interrompu.
            var prevus = new List<string>();
            for (int i = 0; i < fichiersMod.Length - (retirerBepInEx ? 1 : 0); i++) // témoin remis après une panne : pas dans le bilan
                if (empreintesMod[i] != null) prevus.Add(fichiersMod[i]);
            if (retirerBepInEx)
                foreach (var fichier in plan.Fichiers)
                    if (Array.IndexOf(fichiersMod, fichier) < 0) prevus.Add(fichier);

            try
            {
                for (int i = 0; i < fichiersMod.Length; i++)
                    SupprimerVerifie(dossier, fichiersMod[i], empreintesMod[i]);

                if (retirerBepInEx)
                {
                    foreach (var fichier in plan.Fichiers)
                    {
                        if (Array.IndexOf(fichiersMod, fichier) >= 0) continue;
                        SupprimerVerifie(dossier, fichier, plan.Empreintes[fichier]);
                    }
                    foreach (var chemin in plan.Dossiers)
                    {
                        if (!SansReanalyse(dossier, chemin)) throw new IOException("Point de réanalyse : retrait arrêté.");
                        if (Directory.Exists(chemin)) Directory.Delete(chemin, false);
                    }
                }
            }
            catch (Exception e)
            {
                // Un fichier bloqué : remettre le témoin, sinon « Désinstaller » ne pourrait plus finir.
                if (retirerBepInEx)
                {
                    try { RetablirTemoinAbsent(dossier, temoin, contenuDuTemoin); }
                    catch (Exception) { /* Ne pas masquer l'erreur de retrait initiale. */ }
                }
                string suite = retirerBepInEx && !File.Exists(temoin)
                    ? "Le témoin n'a pas pu être remis : supprime le reste à la main."
                    : !temoinDitOui && !EstInstalle(dossier)
                        ? "Pour finir : ferme Steam, clique « Installer », puis « Désinstaller ». Si « Installer » refuse, supprime à la main les fichiers listés ci-dessus."
                        : "Ferme Steam, puis relance « Désinstaller ».";
                // Toujours une IOException, comme avant ; « annonce » : ce texte est à montrer au joueur.
                var interrompu = new IOException("Désinstallation interrompue : " + e.Message
                    + "\n" + Bilan(dossier, prevus) + "\n" + suite, e);
                interrompu.Data["annonce"] = true;
                throw interrompu;
            }

            if (retirerBepInEx)
            {
                return new Resultat("Désinstallé : le mod et BepInEx sont retirés, le jeu est comme à l'origine.", 0);
            }
            return new Resultat(autresMods
                ? "Désinstallé : le mod est retiré. BepInEx est gardé avec les éléments non identifiés."
                : "Désinstallé : le mod est retiré (BepInEx est resté en place).", 0);
        }

    }
}
