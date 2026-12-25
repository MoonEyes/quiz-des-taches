using System;
using System.IO;

// Boîtes de dialogue simulées : le joueur répond toujours « Oui ».
namespace System.Windows.Forms
{
    public interface IWin32Window { }
    public enum DialogResult { OK, Yes, No }
    public enum MessageBoxButtons { OK, YesNo }
    public enum MessageBoxIcon { Information, Question, Warning }
    public static class MessageBox
    {
        public static Action AvantReponse;
        public static DialogResult Show(IWin32Window o, string t, string c, MessageBoxButtons b, MessageBoxIcon i)
        {
            var action = AvantReponse;
            AvantReponse = null;
            if (action != null) action();
            return DialogResult.Yes;
        }
        public static DialogResult Show(string t, string c, MessageBoxButtons b, MessageBoxIcon i) { return DialogResult.OK; }
    }
}

namespace QuizDesTaches
{
    // Masque System.IO.Directory dans l'installateur, pour provoquer une panne (disque plein, fichier bloqué).
    static class Directory
    {
        public static Func<string, bool> Panne;
        static void Verifier(string chemin)
        {
            if (Panne != null && Panne(chemin.Replace('\\', '/'))) throw new IOException("panne provoquée : " + chemin);
        }
        public static bool Exists(string chemin) { return System.IO.Directory.Exists(chemin); }
        public static string[] GetFiles(string d, string motif, SearchOption o) { return System.IO.Directory.GetFiles(d, motif, o); }
        public static void CreateDirectory(string chemin) { Verifier(chemin); System.IO.Directory.CreateDirectory(chemin); }
        public static void Delete(string chemin, bool tout) { Verifier(chemin); System.IO.Directory.Delete(chemin, tout); }
    }
}

namespace AmongQuiz.Tests
{
    // Un dossier de jeu vide, avec « Among Us.exe » seulement.
    public sealed class FauxJeu : IDisposable
    {
        public readonly string Dossier = System.IO.Directory.CreateTempSubdirectory("jeu").FullName;
        public FauxJeu() { File.WriteAllText(Chemin("Among Us.exe"), ""); }
        public string Chemin(string relatif) { return Path.Combine(Dossier, relatif); }
        public bool Existe(string relatif) { return File.Exists(Chemin(relatif)) || System.IO.Directory.Exists(Chemin(relatif)); }
        public void Dispose()
        {
            QuizDesTaches.Directory.Panne = null;
            System.Windows.Forms.MessageBox.AvantReponse = null;
            QuizDesTaches.Installation.AvantSuppressionVerifie = null;
            System.IO.Directory.Delete(Dossier, true);
        }
    }
}
