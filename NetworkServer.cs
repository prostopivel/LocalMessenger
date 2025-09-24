using System.Net;
using System.Net.Sockets;

namespace LocalNetworkMessenger
{
    public class NetworkServer
    {
        private TcpListener listener;
        private CancellationTokenSource cancellationTokenSource;
        private bool isRunning = false;
        private Action<string, string> onMessageReceived;
        private Action<string, string, byte[]> onFileReceived;

        public NetworkServer(Action<string, string> messageCallback, Action<string, string, byte[]> fileCallback)
        {
            onMessageReceived = messageCallback;
            onFileReceived = fileCallback;
        }

        public void StartServer(int port = 8080)
        {
            try
            {
                cancellationTokenSource = new CancellationTokenSource();
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                isRunning = true;

                Task.Run(() => ListenForClients(cancellationTokenSource.Token));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка запуска сервера: {ex.Message}");
            }
        }

        public void StopServer()
        {
            isRunning = false;
            cancellationTokenSource?.Cancel();
            listener?.Stop();
        }

        private async Task ListenForClients(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync();
                    await Task.Run(() => HandleClient(client));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        MessageBox.Show($"Ошибка при подключении клиента: {ex.Message}");
                    }
                }
            }
        }

        private void HandleClient(TcpClient client)
        {
            try
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    string messageType = reader.ReadString();
                    string senderName = reader.ReadString();

                    if (messageType == "TEXT")
                    {
                        string message = reader.ReadString();
                        onMessageReceived?.Invoke(senderName, message);
                    }
                    else if (messageType == "FILE")
                    {
                        string fileName = reader.ReadString();
                        int fileSize = reader.ReadInt32();
                        byte[] fileData = reader.ReadBytes(fileSize);
                        onFileReceived?.Invoke(senderName, fileName, fileData);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка обработки клиента: {ex.Message}");
            }
        }

        public bool IsRunning => isRunning;
    }
}