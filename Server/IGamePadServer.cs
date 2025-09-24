
namespace DcsCockpitLinkServer.Server
{
    public interface IGamePadServer
    {
        Task StartAsync(int port = 5000);
        Task StopAsync();
    }
}