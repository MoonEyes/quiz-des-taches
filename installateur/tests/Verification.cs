using System;
using QuizDesTaches;
class Verification
{
    static string Release(string tag, bool draft, bool pre, string asset, string state)
    {
        return "{\"tag_name\":\"" + tag + "\",\"draft\":" + (draft ? "true" : "false") +
               ",\"prerelease\":" + (pre ? "true" : "false") + ",\"assets\":[{\"name\":\"" +
               asset + "\",\"state\":\"" + state + "\",\"browser_download_url\":\"https://not-official.invalid/\"}]}";
    }
    static void Attend(string attendu, string obtenu, string nom)
    {
        if (attendu != obtenu) throw new Exception(nom + ": résultat incorrect");
        Console.WriteLine("OK " + nom);
    }
    static int Main()
    {
        const string Exe = "Installer-Quiz-des-taches.exe";
        Attend("v0.6.10", MiseAJour.TagDisponible(Release("v0.6.10", false, false, Exe, "uploaded"), "0.6.9"), "comparaison numérique");
        Attend(null, MiseAJour.TagDisponible(Release("v0.6.1", false, false, Exe, "uploaded"), "0.6.1"), "même version");
        Attend(null, MiseAJour.TagDisponible(Release("v0.6.1", false, false, Exe, "uploaded"), "0.6.2"), "pas de downgrade");
        Attend(null, MiseAJour.TagDisponible(Release("v0.7.0", true, false, Exe, "uploaded"), "0.6.2"), "brouillon refusé");
        Attend(null, MiseAJour.TagDisponible(Release("v0.7.0", false, true, Exe, "uploaded"), "0.6.2"), "préversion GitHub refusée");
        Attend(null, MiseAJour.TagDisponible(Release("v0.7.0-rc.1", false, false, Exe, "uploaded"), "0.6.2"), "tag préversion refusé");
        Attend(null, MiseAJour.TagDisponible(Release("v0.7.0", false, false, "alternate.exe", "uploaded"), "0.6.2"), "EXE absent");
        Attend(null, MiseAJour.TagDisponible(Release("v0.7.0", false, false, Exe, "new"), "0.6.2"), "EXE non publié");
        Attend(null, MiseAJour.TagDisponible("not JSON", "0.6.2"), "JSON invalide");
        Attend(null, MiseAJour.TagDisponible(new String('x', 150000), "0.6.2"), "réponse trop longue");
        Attend(null, MiseAJour.TagDisponible(Release("v00.7.0", false, false, Exe, "uploaded"), "0.6.2"), "zéro initial rejeté");
        Attend(null, MiseAJour.PageOfficielle("javascript:alert(1)"), "URL arbitraire refusée");
        Attend("https://github.com/MoonEyes/quiz-des-taches/releases/tag/v0.6.10", MiseAJour.PageOfficielle("v0.6.10"), "page officielle sans URL de l’API");
        return 0;
    }
}
