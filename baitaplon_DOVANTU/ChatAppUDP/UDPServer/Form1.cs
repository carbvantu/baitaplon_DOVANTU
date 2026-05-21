using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace UDPServer
{
    public partial class Form1 : Form
    {
        private UdpClient udpServer;
        private IPEndPoint remoteEndPoint;
        private List<IPEndPoint> clientEndPoints;
        private bool isRunning;

        public Form1()
        {
            InitializeComponent();
            clientEndPoints = new List<IPEndPoint>();
            this.FormClosing += Form1_FormClosing;
            this.Load += Form1_Load;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            // Tự động mở Client khi khởi động trong Visual Studio (chế độ Debug)
            #if DEBUG
            TryOpenClient();
            #endif
        }

        private void btnStartListening_Click(object sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(txtPort.Text) || !int.TryParse(txtPort.Text, out int port))
                {
                    MessageBox.Show("Please enter a valid port number.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Khởi tạo UdpClient để lắng nghe trên port được chọn
                udpServer = new UdpClient(port);
                
                // Điểm cuối đại diện cho bất kỳ IP/Port nào để nhận dữ liệu từ mọi nguồn
                remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
                
                isRunning = true;
                lstMessages.Items.Add($"Server started listening on port {port}...");
                
                btnStartListening.Enabled = false;
                btnStopServer.Enabled = true;
                txtPort.Enabled = false;

                // Khởi chạy tác vụ lắng nghe không đồng bộ
                Task.Run(() => ListenForMessages());
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error starting server: {ex.Message}", "Server Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ListenForMessages()
        {
            while (isRunning)
            {
                try
                {
                    // Lắng nghe dữ liệu đến
                    IPEndPoint clientEP = new IPEndPoint(IPAddress.Any, 0);
                    byte[] receivedBytes = udpServer.Receive(ref clientEP);
                    string receivedMessage = Encoding.UTF8.GetString(receivedBytes);

                    // Cập nhật danh sách clients nếu đây là client mới
                    if (!clientEndPoints.Any(ep => ep.Address.ToString() == clientEP.Address.ToString() && ep.Port == clientEP.Port))
                    {
                        clientEndPoints.Add(clientEP);
                        Invoke((MethodInvoker)delegate
                        {
                            lstClients.Items.Add(clientEP.ToString());
                        });
                    }

                    // Hiển thị tin nhắn lên danh sách
                    Invoke((MethodInvoker)delegate
                    {
                        lstMessages.Items.Add($"[{DateTime.Now.ToString("HH:mm:ss")}] Received from {clientEP}: {receivedMessage}");
                        // Auto scroll
                        lstMessages.SelectedIndex = lstMessages.Items.Count - 1;
                        lstMessages.SelectedIndex = -1;
                    });

                    // Xử lý gói tin CHECK đặc biệt nếu có
                    if (receivedMessage == "CHECK")
                    {
                        byte[] responseBytes = Encoding.UTF8.GetBytes("SERVER_ACTIVE");
                        udpServer.Send(responseBytes, responseBytes.Length, clientEP);
                    }
                }
                catch (Exception ex)
                {
                    if (isRunning)
                    {
                        Invoke((MethodInvoker)delegate
                        {
                            lstMessages.Items.Add($"Error receiving: {ex.Message}");
                        });
                    }
                    break;
                }
            }
        }

        private void btnStopServer_Click(object sender, EventArgs e)
        {
            StopServer();
        }

        private void StopServer()
        {
            if (isRunning)
            {
                isRunning = false;
                if (udpServer != null)
                {
                    // Đóng UdpClient để giải phóng port
                    udpServer.Close();
                    udpServer = null;
                }

                lstMessages.Items.Add("Server stopped.");
                btnStartListening.Enabled = true;
                btnStopServer.Enabled = false;
                txtPort.Enabled = true;
            }
        }

        private void btnSend_Click(object sender, EventArgs e)
        {
            if (!isRunning)
            {
                MessageBox.Show("Please start the server first.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string message = txtMessage.Text.Trim();
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(message);

                // Nếu có một client được chọn trong danh sách, chỉ gửi cho client đó
                if (lstClients.SelectedIndex != -1)
                {
                    IPEndPoint selectedClient = clientEndPoints[lstClients.SelectedIndex];
                    udpServer.Send(data, data.Length, selectedClient);
                    lstMessages.Items.Add($"[{DateTime.Now.ToString("HH:mm:ss")}] Sent to {selectedClient}: {message}");
                }
                // Nếu không chọn client nào, gửi tới tất cả các client đã biết
                else
                {
                    if (clientEndPoints.Count == 0)
                    {
                        MessageBox.Show("No clients connected to send messages to.", "Send Error", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    foreach (var client in clientEndPoints)
                    {
                        udpServer.Send(data, data.Length, client);
                    }
                    lstMessages.Items.Add($"[{DateTime.Now.ToString("HH:mm:ss")}] Sent to all clients: {message}");
                }

                txtMessage.Clear();
                // Auto scroll
                lstMessages.SelectedIndex = lstMessages.Items.Count - 1;
                lstMessages.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error sending message: {ex.Message}", "Send Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void TryOpenClient()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            
            // Các đường dẫn tương đối có thể có của file UDPClient.exe
            string[] possiblePaths = new string[]
            {
                Path.Combine(baseDir, "UDPClient.exe"), // Khi deploy chung thư mục
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\UDPClient\bin\Debug\UDPClient.exe")), // Khi debug bằng Visual Studio (tương đối từ UDPServer\bin\Debug)
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\UDPClient\bin\Debug\UDPClient.exe")),
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\UDPClient\bin\Release\UDPClient.exe")),
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\UDPClient\bin\Debug\UDPClient.exe"))
            };

            string clientPath = "";
            foreach (var path in possiblePaths)
            {
                if (File.Exists(path))
                {
                    clientPath = path;
                    break;
                }
            }

            if (!string.IsNullOrEmpty(clientPath))
            {
                try
                {
                    Process.Start(clientPath);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not start Client: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                MessageBox.Show("Could not find 'UDPClient.exe'.\nPlease make sure that UDPClient project is compiled successfully.", 
                    "File Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnClearClientList_Click(object sender, EventArgs e)
        {
            lstClients.Items.Clear();
            clientEndPoints.Clear();
        }

        private void btnClearMessage_Click(object sender, EventArgs e)
        {
            lstMessages.Items.Clear();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            StopServer();
        }
    }
}
