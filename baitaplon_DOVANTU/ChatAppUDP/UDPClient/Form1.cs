using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace UDPClient
{
    public partial class Form1 : Form
    {
        private UdpClient udpClient;
        private IPEndPoint serverEndPoint;
        private bool isRunning;

        public Form1()
        {
            InitializeComponent();
            this.FormClosing += Form1_FormClosing;
        }

        private void btnConnect_Click(object sender, EventArgs e)
        {
            try
            {
                string ipStr = txtServerIP.Text.Trim();
                if (string.IsNullOrEmpty(ipStr) || !IPAddress.TryParse(ipStr, out IPAddress ipAddress))
                {
                    MessageBox.Show("Please enter a valid Server IP Address.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (string.IsNullOrEmpty(txtPort.Text) || !int.TryParse(txtPort.Text, out int port))
                {
                    MessageBox.Show("Please enter a valid Port number.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Điểm cuối của Server
                serverEndPoint = new IPEndPoint(ipAddress, port);

                // Khởi tạo UdpClient với port tự động được Windows cấp phát
                udpClient = new UdpClient(0);

                isRunning = true;
                lstMessages.Items.Add($"Connected to server at {serverEndPoint}...");
                
                btnConnect.Enabled = false;
                btnDisconnect.Enabled = true;
                txtServerIP.Enabled = false;
                txtPort.Enabled = false;

                // Bắt đầu lắng nghe tin nhắn từ Server trên một Task mới
                Task.Run(() => ListenForMessages());

                // Gửi tin nhắn đầu tiên (CHECK) để Server biết thông tin IP/Port của Client
                byte[] connectMsg = Encoding.UTF8.GetBytes("CHECK");
                udpClient.Send(connectMsg, connectMsg.Length, serverEndPoint);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error connecting to server: {ex.Message}", "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ListenForMessages()
        {
            while (isRunning)
            {
                try
                {
                    IPEndPoint fromEP = new IPEndPoint(IPAddress.Any, 0);
                    byte[] receivedBytes = udpClient.Receive(ref fromEP);
                    string receivedMessage = Encoding.UTF8.GetString(receivedBytes);

                    // Bỏ qua nếu là tin nhắn SERVER_ACTIVE phản hồi cho gói CHECK
                    if (receivedMessage == "SERVER_ACTIVE")
                    {
                        Invoke((MethodInvoker)delegate
                        {
                            lstMessages.Items.Add($"[{DateTime.Now.ToString("HH:mm:ss")}] Checked connection: Server is online.");
                        });
                        continue;
                    }

                    // Hiển thị tin nhắn nhận được từ Server
                    Invoke((MethodInvoker)delegate
                    {
                        lstMessages.Items.Add($"[{DateTime.Now.ToString("HH:mm:ss")}] Received: {receivedMessage}");
                        // Auto scroll
                        lstMessages.SelectedIndex = lstMessages.Items.Count - 1;
                        lstMessages.SelectedIndex = -1;
                    });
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

        private void btnDisconnect_Click(object sender, EventArgs e)
        {
            DisconnectFromServer();
        }

        private void DisconnectFromServer()
        {
            if (isRunning)
            {
                isRunning = false;
                if (udpClient != null)
                {
                    // Gửi tin nhắn thông báo ngắt kết nối nếu cần
                    try
                    {
                        byte[] disconnectMsg = Encoding.UTF8.GetBytes("Client disconnected");
                        udpClient.Send(disconnectMsg, disconnectMsg.Length, serverEndPoint);
                    }
                    catch { }

                    udpClient.Close();
                    udpClient = null;
                }

                lstMessages.Items.Add("Disconnected from server.");
                btnConnect.Enabled = true;
                btnDisconnect.Enabled = false;
                txtServerIP.Enabled = true;
                txtPort.Enabled = true;
            }
        }

        private void btnSend_Click(object sender, EventArgs e)
        {
            if (!isRunning || udpClient == null)
            {
                MessageBox.Show("Please connect to the server first.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string message = txtMessage.Text.Trim();
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            try
            {
                byte[] bytesToSend = Encoding.UTF8.GetBytes(message);
                udpClient.Send(bytesToSend, bytesToSend.Length, serverEndPoint);

                lstMessages.Items.Add($"[{DateTime.Now.ToString("HH:mm:ss")}] Sent: {message}");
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

        private void btnClear_Click(object sender, EventArgs e)
        {
            lstMessages.Items.Clear();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            DisconnectFromServer();
        }
    }
}
