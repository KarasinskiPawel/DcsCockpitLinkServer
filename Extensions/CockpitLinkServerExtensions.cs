using DcsCockpitLinkServer.Server;
using DcsCockpitLinkServer.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace DcsCockpitLinkServer.Extensions
{
    public static class CockpitLinkServerExtensions
    {
        public static void AddExtensions(this IServiceCollection services)
        {
            try
            {
                //Modele danych
                services.AddSingleton<MainPageVM>();

                //Strony
                services.AddSingleton<MainPage>();

                //Logika
                services.AddSingleton<IGamePadServer, GamePadServer>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Błąd podczas rejestracji GamePadServer: {ex.Message}");
            }           
        }
    }
}
