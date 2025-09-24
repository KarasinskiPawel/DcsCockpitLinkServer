using DcsCockpitLinkServer.Server;
using DcsCockpitLinkServer.ViewModels;
using Microsoft.Maui.Controls;

namespace DcsCockpitLinkServer
{
    public partial class MainPage : ContentPage
    {
        private readonly IGamePadServer _server;
        private MainPageVM _vm;

        public MainPage(
            IGamePadServer server,
            MainPageVM vM
            )
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            _vm = vM ?? throw new ArgumentNullException(nameof(vM));

            InitializeComponent();

            BindingContext = vM;
        }

        private void OnStartClicked(object sender, EventArgs e)
        {
            _server.StartAsync();

            //SemanticScreenReader.Announce(CounterBtn.Text);
        }

        private void OnStopClicked(object sender, EventArgs e)
        {
            _server.StopAsync();
        }
    }

}
