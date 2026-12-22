class Demo : Form
{
    GameMenu menu;
    [STAThread] static void Main(string[] args)
    {
        if (args is ["--identify", ..])
        {
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            try
            {
                if (args.Length != 2) throw new ArgumentException("Usage: GameBar --identify <path>");
                var client = ClientBuild.Read(args[1]);
                Console.WriteLine($"{client.Version} {client.Build} {client.Identifier ?? "unknown"}");
                Environment.ExitCode = client.Identifier == null ? 1 : 0;
            }
            catch (Exception e) when (e is InvalidDataException or IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
            {
                Console.Error.WriteLine(e.Message);
                Environment.ExitCode = 2;
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new Demo());
    }

    Demo()
    {
        ClientSize = new Size(1280,720);
        BackColor = Color.Black;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        menu = new GameMenu(Handle);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 2) { menu?.Dispose(); menu = null; }
        if (menu?.Handle(m.Msg, m.WParam, m.LParam) == true) return;
        base.WndProc(ref m);
    }

}
