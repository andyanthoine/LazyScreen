using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LazyScreen;

/// <summary>Verrouiller, mettre en veille, redemarrer, eteindre le PC (depuis la telecommande).</summary>
static class PcPower
{
    [DllImport("user32.dll", SetLastError = true)] static extern bool LockWorkStation();
    [DllImport("powrprof.dll")] static extern bool IsPwrHibernateAllowed();

    public const int Delay = 10; // secondes pour annuler, sur le PC et sur le telephone

    static bool CanHibernate { get { try { return IsPwrHibernateAllowed(); } catch { return false; } } }

    /// <summary>Actions proposees, dans l'ordre d'affichage.</summary>
    public static List<string> Available()
    {
        var l = new List<string> { "lock", "sleep" };
        if (CanHibernate) l.Add("hibernate");
        l.AddRange(new[] { "restart", "shutdown", "logoff" });
        return l;
    }

    public static string Name(string k) => k switch
    {
        "lock" => L.T("Lock", "Verrouiller"),
        "sleep" => L.T("Sleep", "Mettre en veille"),
        "hibernate" => L.T("Hibernate", "Veille prolongée"),
        "restart" => L.T("Restart", "Redémarrer"),
        "shutdown" => L.T("Shut down", "Éteindre"),
        "logoff" => L.T("Sign out", "Se déconnecter"),
        _ => k,
    };

    /// <summary>Texte du compte a rebours, avec {0} pour les secondes.</summary>
    public static string Countdown(string k) => k switch
    {
        "sleep" => L.T("The PC goes to sleep in {0} s", "Mise en veille dans {0} s"),
        "hibernate" => L.T("The PC hibernates in {0} s", "Veille prolongée dans {0} s"),
        "restart" => L.T("The PC restarts in {0} s", "Redémarrage dans {0} s"),
        "shutdown" => L.T("The PC shuts down in {0} s", "Arrêt du PC dans {0} s"),
        "logoff" => L.T("Signing out in {0} s", "Déconnexion dans {0} s"),
        _ => "{0}",
    };

    public static string Title(string k) => k switch
    {
        "sleep" => L.T("Putting the PC to sleep", "Mise en veille du PC"),
        "hibernate" => L.T("Hibernating the PC", "Veille prolongée du PC"),
        "restart" => L.T("Restarting the PC", "Redémarrage du PC"),
        "shutdown" => L.T("Shutting down the PC", "Arrêt du PC"),
        "logoff" => L.T("Signing out", "Déconnexion"),
        _ => k,
    };

    /// <summary>PC verrouille : Windows refuse un arret ou un redemarrage non force (erreur 1271).</summary>
    public static bool NeedsForce(string k) => k is "restart" or "shutdown" && Native.SessionLocked();

    public static string LockedWarning => L.T("The PC is locked: unsaved work will be lost.", "Le PC est verrouillé : le travail non enregistré sera perdu.");

    /// <summary>force : l'utilisateur a accepte l'avertissement (utilise seulement si le PC est verrouille). failed : refus de Windows.</summary>
    public static void Run(string k, bool force = false, Action<string> failed = null)
    {
        force = force && NeedsForce(k);
        Settings.LogLine($"PC power from the phone: {k}{(force ? " (locked, forced)" : "")}");
        switch (k)
        {
            case "lock":
                if (!LockWorkStation()) throw new Win32Exception();
                break;
            case "sleep":
                if (!Application.SetSuspendState(PowerState.Suspend, false, false)) throw new Win32Exception();
                break;
            case "hibernate":
                if (!Application.SetSuspendState(PowerState.Hibernate, false, false)) throw new Win32Exception();
                break;
            // arret normal (pas force) : un programme avec du travail non enregistre peut encore demander
            case "restart": Shutdown("/r /t 0" + (force ? " /f" : ""), failed); break;
            case "shutdown": Shutdown("/s /t 0" + (force ? " /f" : ""), failed); break;
            case "logoff": Shutdown("/l", failed); break;
            default: throw new ArgumentException(k);
        }
    }

    static void Shutdown(string args, Action<string> failed)
    {
        var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), args)
        {
            UseShellExecute = false, CreateNoWindow = true,
        });
        // shutdown.exe rend la main tout de suite : un code different de 0 est un refus de Windows
        Task.Run(() =>
        {
            using (p)
            {
                p.WaitForExit();
                if (p.ExitCode == 0) return;
                string msg = new Win32Exception(p.ExitCode).Message;
                Settings.LogLine($"PC power refused by Windows (shutdown {args}, error {p.ExitCode}): {msg}");
                failed?.Invoke(msg);
            }
        });
    }
}
