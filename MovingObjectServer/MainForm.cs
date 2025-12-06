using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MovingObjectServer
{
    public partial class MainForm : Form
    {
        private TcpListener? listener;
        private readonly List<TcpClient> clients = new List<TcpClient>();
        private readonly object clientsLock = new object();
        private CancellationTokenSource cts = new CancellationTokenSource();

        // Movement state
        private readonly int canvasWidth = 460;
        private readonly int canvasHeight = 307;
        private readonly int size = 30;
        private int x = 0;
        private int y = 50;
        private int dx = 4;

        public MainForm()
        {
            InitializeComponent();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            StartServer(4000);
            _ = Task.Run(MovementLoop);
        }

        private void StartServer(int port)
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            _ = Task.Run(() => AcceptLoop(cts.Token));
            UpdateStatus($"Listening on port {port}");
        }

        private async Task AcceptLoop(CancellationToken token)
        {
            if (listener == null) return;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync(token);
                    lock (clientsLock) clients.Add(client);
                    UpdateClientCount();
                    UpdateStatus($"Client connected: {client.Client.RemoteEndPoint}");
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    UpdateStatus("Accept error: " + ex.Message);
                }
            }
        }

        private async Task MovementLoop()
        {
            while (!cts.IsCancellationRequested)
            {
                x += dx;
                if (x < 0 || x > canvasWidth - size) dx = -dx;

                BroadcastPosition(x, y);

                InvalidatePreview();

                await Task.Delay(30);
            }
        }

        private void BroadcastPosition(int x, int y)
        {
            byte[] data = new byte[8];
            Array.Copy(BitConverter.GetBytes(x), 0, data, 0, 4);
            Array.Copy(BitConverter.GetBytes(y), 0, data, 4, 4);

            lock (clientsLock)
            {
                for (int i = clients.Count - 1; i >= 0; i--)
                {
                    var c = clients[i];
                    try
                    {
                        var stream = c.GetStream();
                        stream.WriteAsync(data, 0, data.Length).ContinueWith(t =>
                        {
                            if (t.IsFaulted)
                            {
                                lock (clientsLock) clients.Remove(c);
                                try { c.Close(); } catch { }
                                UpdateClientCount();
                            }
                        });
                    }
                    catch
                    {
                        try { c.Close(); } catch { }
                        clients.RemoveAt(i);
                        UpdateClientCount();
                    }
                }
            }
        }

        private void UpdateClientCount()
        {
            if (labelClients.IsHandleCreated)
                labelClients.Invoke(() => labelClients.Text = "Clients: " + clients.Count);
            else
                labelClients.Text = "Clients: " + clients.Count;
        }

        private void UpdateStatus(string text)
        {
            if (labelStatus.IsHandleCreated)
                labelStatus.Invoke(() => labelStatus.Text = text);
            else
                labelStatus.Text = text;
        }

        private void InvalidatePreview()
        {
            if (panelPreview.IsHandleCreated)
                panelPreview.Invoke(() => panelPreview.Invalidate());
        }

        private void panelPreview_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.Clear(Color.White);
            using var brush = new SolidBrush(Color.Red);
            e.Graphics.FillRectangle(brush, x, y, size, size);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            cts.Cancel();
            try { listener?.Stop(); } catch { }
            lock (clientsLock)
            {
                foreach (var c in clients) try { c.Close(); } catch { }
                clients.Clear();
            }
            base.OnFormClosing(e);
        }
    }
}
