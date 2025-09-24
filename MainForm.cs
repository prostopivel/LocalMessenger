using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LocalNetworkMessenger
{
    public partial class MainForm : Form
    {
        private NetworkServer server;
        private List<string> availableHosts = new List<string>();
        private string currentUser = Environment.UserName;

        public MainForm()
        {
            InitializeComponent();
            InitializeApp();
        }

        private void InitializeApp()
        {
            server = new NetworkServer(OnMessageReceived, OnFileReceived);
            server.StartServer();

            RefreshHostsList();

            SetupUI();
        }

        private void SetupUI()
        {
            this.Text = "Локальный мессенджер - " + currentUser;
            this.Size = new Size(600, 500);

            Button refreshBtn = new Button()
            {
                Text = "Обновить список",
                Location = new Point(10, 10),
                Size = new Size(100, 30)
            };
            refreshBtn.Click += (s, e) => RefreshHostsList();
            this.Controls.Add(refreshBtn);

            ListBox hostsList = new ListBox()
            {
                Location = new Point(10, 50),
                Size = new Size(560, 200)
            };
            hostsList.DataSource = availableHosts;
            this.Controls.Add(hostsList);

            TextBox messageBox = new TextBox()
            {
                Location = new Point(10, 260),
                Size = new Size(400, 60),
                Multiline = true,
                Height = 70
            };
            this.Controls.Add(messageBox);

            Button sendMessageBtn = new Button()
            {
                Text = "Отправить сообщение",
                Location = new Point(420, 260),
                Size = new Size(150, 30)
            };
            sendMessageBtn.Click += (s, e) => SendMessage(hostsList, messageBox);
            this.Controls.Add(sendMessageBtn);

            Button sendFileBtn = new Button()
            {
                Text = "Отправить файл",
                Location = new Point(420, 300),
                Size = new Size(150, 30)
            };
            sendFileBtn.Click += (s, e) => SendFile(hostsList);
            this.Controls.Add(sendFileBtn);

            TextBox chatBox = new TextBox()
            {
                Location = new Point(10, 340),
                Size = new Size(560, 110),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical
            };
            this.Controls.Add(chatBox);
        }

        private void RefreshHostsList()
        {
            availableHosts.Clear();

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();

                foreach (NetworkInterface ni in interfaces)
                {
                    if (ni.OperationalStatus != OperationalStatus.Up)
                        continue;

                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Unknown)
                        continue;

                    IPInterfaceProperties ipProps = ni.GetIPProperties();

                    foreach (UnicastIPAddressInformation ip in ipProps.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string localIP = ip.Address.ToString();
                            IPAddress subnetMask = ip.IPv4Mask;

                            availableHosts.Add($"Этот компьютер ({ni.Name} - {localIP})");

                            if (subnetMask != null)
                            {
                                ScanSubnet(localIP, subnetMask);
                            }
                        }
                    }
                }

                if (availableHosts.Count == 0)
                {
                    string localIP = GetLocalIPAddress();
                    availableHosts.Add($"Этот компьютер ({localIP})");
                    ScanSimpleSubnet(localIP);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сканирования сети: {ex.Message}");
                string localIP = GetLocalIPAddress();
                availableHosts.Add($"Этот компьютер ({localIP})");
                ScanSimpleSubnet(localIP);
            }
        }

        private void ScanSubnet(string localIP, IPAddress subnetMask)
        {
            try
            {
                byte[] ipBytes = IPAddress.Parse(localIP).GetAddressBytes();
                byte[] maskBytes = subnetMask.GetAddressBytes();

                byte[] networkBytes = new byte[4];
                for (int i = 0; i < 4; i++)
                {
                    networkBytes[i] = (byte)(ipBytes[i] & maskBytes[i]);
                }

                byte[] broadcastBytes = new byte[4];
                for (int i = 0; i < 4; i++)
                {
                    broadcastBytes[i] = (byte)(networkBytes[i] | ~maskBytes[i]);
                }

                for (int i = 1; i < 254; i++)
                {
                    byte[] targetBytes = new byte[4];
                    Array.Copy(networkBytes, targetBytes, 4);
                    targetBytes[3] = (byte)i;

                    if (targetBytes[3] == 0) continue;

                    if (targetBytes[3] == 255) continue;

                    if (targetBytes[0] == ipBytes[0] && targetBytes[1] == ipBytes[1] &&
                        targetBytes[2] == ipBytes[2] && targetBytes[3] == ipBytes[3]) continue;

                    string targetIP = $"{targetBytes[0]}.{targetBytes[1]}.{targetBytes[2]}.{targetBytes[3]}";

                    CheckHostAvailability(targetIP);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка сканирования подсети: {ex.Message}");
            }
        }

        private async void CheckHostAvailability(string ipAddress)
        {
            try
            {
                using (var ping = new System.Net.NetworkInformation.Ping())
                {
                    var reply = await ping.SendPingAsync(ipAddress, 1000);

                    if (reply.Status == System.Net.NetworkInformation.IPStatus.Success)
                    {
                        string hostName = ipAddress;
                        try
                        {
                            var hostEntry = await Dns.GetHostEntryAsync(ipAddress);
                            hostName = hostEntry.HostName;
                        }
                        catch
                        {
                        }

                        if (InvokeRequired)
                        {
                            Invoke(new Action<string, string>(AddAvailableHost), ipAddress, hostName);
                        }
                        else
                        {
                            AddAvailableHost(ipAddress, hostName);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private void AddAvailableHost(string ipAddress, string hostName)
        {
            string displayName = hostName != ipAddress ?
                $"{hostName} ({ipAddress})" :
                $"Компьютер {ipAddress}";

            if (!availableHosts.Contains(displayName))
            {
                availableHosts.Add(displayName);

                foreach (Control control in this.Controls)
                {
                    if (control is ListBox listBox)
                    {
                        listBox.DataSource = null;
                        listBox.DataSource = availableHosts;
                        break;
                    }
                }
            }
        }

        private void ScanSimpleSubnet(string localIP)
        {
            string baseIP = localIP.Substring(0, localIP.LastIndexOf('.'));
            for (int i = 1; i <= 254; i++)
            {
                string ip = $"{baseIP}.{i}";
                if (ip != localIP)
                {
                    CheckHostAvailability(ip);
                }
            }
        }

        private string GetLocalIPAddress()
        {
            try
            {
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    socket.Connect("8.8.8.8", 65530);
                    IPEndPoint endPoint = socket.LocalEndPoint as IPEndPoint;
                    return endPoint.Address.ToString();
                }
            }
            catch
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork)
                    {
                        return ip.ToString();
                    }
                }
                return "127.0.0.1";
            }
        }

        private void SendMessage(ListBox hostsList, TextBox messageBox)
        {
            if (hostsList.SelectedItem == null)
            {
                MessageBox.Show("Выберите получателя");
                return;
            }

            if (string.IsNullOrEmpty(messageBox.Text))
            {
                MessageBox.Show("Введите сообщение");
                return;
            }

            string? target = hostsList.SelectedItem.ToString();
            string ipAddress = ExtractIPFromString(target);

            try
            {
                using (TcpClient client = new TcpClient(ipAddress, 8080))
                using (NetworkStream stream = client.GetStream())
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    writer.Write("TEXT");
                    writer.Write(currentUser);
                    writer.Write(messageBox.Text);
                }

                AddMessageToChat("Я", messageBox.Text);
                messageBox.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка отправки: {ex.Message}");
            }
        }

        private void SendFile(ListBox hostsList)
        {
            if (hostsList.SelectedItem == null)
            {
                MessageBox.Show("Выберите получателя");
                return;
            }

            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    string? target = hostsList.SelectedItem.ToString();
                    string ipAddress = ExtractIPFromString(target);

                    try
                    {
                        byte[] fileData = File.ReadAllBytes(dialog.FileName);

                        using (TcpClient client = new TcpClient(ipAddress, 8080))
                        using (NetworkStream stream = client.GetStream())
                        using (BinaryWriter writer = new BinaryWriter(stream))
                        {
                            writer.Write("FILE");
                            writer.Write(currentUser);
                            writer.Write(Path.GetFileName(dialog.FileName));
                            writer.Write(fileData.Length);
                            writer.Write(fileData);
                        }

                        AddMessageToChat("Я", $"Отправлен файл: {Path.GetFileName(dialog.FileName)}");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Ошибка отправки файла: {ex.Message}");
                    }
                }
            }
        }

        private void OnMessageReceived(string sender, string message)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string, string>(OnMessageReceived), sender, message);
                return;
            }

            AddMessageToChat(sender, message);
        }

        private void OnFileReceived(string sender, string fileName, byte[] fileData)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string, string, byte[]>(OnFileReceived), sender, fileName, fileData);
                return;
            }

            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.FileName = fileName;
                dialog.Filter = "Все файлы (*.*)|*.*";

                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    File.WriteAllBytes(dialog.FileName, fileData);
                    AddMessageToChat(sender, $"Отправлен файл: {fileName} (сохранен как {dialog.FileName})");
                }
            }
        }

        private void AddMessageToChat(string sender, string message)
        {
            foreach (Control control in this.Controls)
            {
                if (control is TextBox textBox && textBox.Multiline && textBox.ReadOnly)
                {
                    textBox.AppendText($"[{DateTime.Now:HH:mm}] {sender}: {message}{Environment.NewLine}");
                    break;
                }
            }
        }

        private string ExtractIPFromString(string input)
        {
            int start = input.IndexOf('(') + 1;
            int end = input.IndexOf(')');
            if (start > 0 && end > start)
            {
                return input.Substring(start, end - start);
            }
            return "127.0.0.1";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            server?.StopServer();
            base.OnFormClosing(e);
        }
    }
}
