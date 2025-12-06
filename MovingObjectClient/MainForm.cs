using System;
using System.Drawing;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MovingObjectClient
{
    public partial class MainForm : Form
    {
        private TcpClient? client;
        private NetworkStream? ns;
        private int rx = 0;
        private int ry = 0;

        public MainForm()
        {
            InitializeComponent();
        }

        private async void buttonConnect_Click(object sender, EventArgs e)
        {
            try
            {
                buttonConnect.Enabled = false;
                string host = textBoxAddress.Text.Trim();
                int port = int.TryParse(textBoxPort.Text, out var p) ? p : 4000;
                client = new TcpClient();
                await client.ConnectAsync(host, port);
                ns = client.GetStream();
                _ = Task.Run(ReceiveLoop);
                buttonConnect.Text = "Connected";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Connect failed: " + ex.Message);
                buttonConnect.Enabled = true;
            }
        }

        private void panelDraw_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.Clear(Color.White);
            using var brush = new SolidBrush(Color.Blue);
            e.Graphics.FillRectangle(brush, rx, ry, 30, 30);
        }

        private async Task ReceiveLoop()
        {
            if (ns == null) return;
            var buf = new byte[8];
            try
            {
                while (true)
                {
                    int read = 0;
                    while (read < 8)
                    {
                        int r = await ns.ReadAsync(buf, read, 8 - read);
                        if (r == 0) throw new Exception("Disconnected");
                        read += r;
                    }

                    int x = BitConverter.ToInt32(buf, 0);
                    int y = BitConverter.ToInt32(buf, 4);
                    rx = x; ry = y;
                    if (panelDraw.IsHandleCreated) panelDraw.Invoke(() => panelDraw.Invalidate());
                }
            }
            catch (Exception ex)
            {
                try { client?.Close(); } catch { }
                panelDraw.Invoke(() => MessageBox.Show("Connection lost: " + ex.Message));
                panelDraw.Invoke(() => buttonConnect.Enabled = true);
            }
        }
    }
}
