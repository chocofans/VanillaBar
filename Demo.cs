class Demo : Form
{
    GameMenu menu;
    [STAThread] static void Main()
    {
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
        if (menu?.Handle(ref m) == true) return;
        base.WndProc(ref m);
    }

}
