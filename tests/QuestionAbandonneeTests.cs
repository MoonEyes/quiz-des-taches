using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Xunit;

namespace AmongQuiz.Tests
{
    public class QuestionAbandonneeTests
    {
        // Le site répond à la première lecture après les 4 s d'attente du mod, mais avant les 5 s de l'appel.
        [Fact]
        public void La_question_abandonnee_ne_ferme_pas_celle_qui_est_affichee()
        {
            var libre = new TcpListener(IPAddress.Loopback, 0);
            libre.Start();
            int port = ((IPEndPoint)libre.LocalEndpoint).Port;
            libre.Stop();
            using var site = new HttpListener();
            site.Prefixes.Add($"http://127.0.0.1:{port}/");
            site.Start();

            var closes = new Dictionary<int, bool>(); // rang -> verdict du premier envoi, seul pris en compte
            int rangCourant = 1, lectures = 0;
            _ = Task.Run(async () =>
            {
                while (site.IsListening)
                {
                    var c = await site.GetContextAsync();
                    _ = Task.Run(async () =>
                    {
                        var corps = await new StreamReader(c.Request.InputStream).ReadToEndAsync();
                        string reponse = "{\"jeton\":\"J\"}";
                        if (c.Request.HttpMethod == "GET")
                        {
                            int rang;
                            lock (closes) rang = rangCourant;
                            if (Interlocked.Increment(ref lectures) == 1) await Task.Delay(4500);
                            reponse = JsonSerializer.Serialize(new { millisecondes_restantes = 30000, question = new { rang, question = "Q", answer_a = "bonne", answer_b = "x", answer_c = "y", answer_d = "z" } });
                        }
                        else if (c.Request.Url.AbsolutePath.EndsWith("/repondre"))
                        {
                            using var d = JsonDocument.Parse(corps);
                            int rang = d.RootElement.GetProperty("rang").GetInt32();
                            lock (closes)
                            {
                                if (!closes.ContainsKey(rang)) { closes[rang] = d.RootElement.GetProperty("lettre").GetString() == "A"; rangCourant = rang + 1; }
                                reponse = JsonSerializer.Serialize(new { juste = closes[rang], bonne_lettre = "A" });
                            }
                        }
                        var octets = Encoding.UTF8.GetBytes(reponse);
                        c.Response.OutputStream.Write(octets);
                        c.Response.Close();
                    });
                }
            });

            SiteApi.Adresse = $"http://127.0.0.1:{port}";
            var quiz = new QuizOverlay(IntPtr.Zero);
            T Champ<T>(string nom) => (T)typeof(QuizOverlay)
                .GetField(nom, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance).GetValue(quiz);
            void Ouvrir() => Minigame.Instance = new Minigame { MyTask = new NormalPlayerTask() };
            void JouerJusqua(Func<bool> fini)
            {
                var limite = Time.time + 12f;
                while (!fini())
                {
                    Assert.True(Time.time < limite, "le quiz n'avance plus");
                    quiz.Update();
                    Thread.Sleep(16); // une image
                }
            }

            Ouvrir();
            JouerJusqua(() => Minigame.Instance == null); // abandon à 4 s
            quiz.Update();
            Ouvrir();                                     // le joueur rouvre la tâche
            JouerJusqua(() => Champ<Question>("question") != null);
            var lecture = Time.time + 1f;
            JouerJusqua(() => Time.time >= lecture);
            Input.Appuye = KeyCode.Alpha1;                // bonne réponse
            JouerJusqua(() => Champ<bool>("repondu") && !Champ<bool>("verification"));

            Assert.True(Champ<bool>("juste"));
        }
    }
}
