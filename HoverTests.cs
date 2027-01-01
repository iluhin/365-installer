using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Standalone UI regression test for the built EXE. Run on a test desktop.
// It moves the pointer over controls but never starts setup or opens a file.
static class HoverTests {
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly Assembly App=Assembly.LoadFrom("ILUHIN-365.exe");
    static readonly Type WindowType=App.GetType("Iluhin.Window",true);
    static readonly Type InventoryType=App.GetType("Iluhin.Inventory",true);

    static Form CreateWindow(float scale,bool installed) {
        object inventory=Activator.CreateInstance(InventoryType,true);
        if(installed) {
            InventoryType.GetField("Product",Hidden).SetValue(inventory,0);
            InventoryType.GetField("Bits",Hidden).SetValue(inventory,64);
        }
        return (Form)Activator.CreateInstance(WindowType,Hidden,null,new object[]{inventory,scale},null);
    }

    // Reproduce a reused paint buffer by filling it before calling the foreground pass.
    static byte[] Frame(Control tile,Color previous) {
        using(var image=new Bitmap(tile.Width,tile.Height,PixelFormat.Format32bppArgb)) {
            using(var g=Graphics.FromImage(image))
            using(var args=new PaintEventArgs(g,tile.ClientRectangle)) {
                g.Clear(previous);
                tile.GetType().GetMethod("OnPaint",Hidden).Invoke(tile,new object[]{args});
            }
            var data=image.LockBits(tile.ClientRectangle,ImageLockMode.ReadOnly,image.PixelFormat);
            var pixels=new byte[data.Stride*data.Height];
            try {Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}
            finally {image.UnlockBits(data);}
            return pixels;
        }
    }

    static void Check(bool ok,Control button,string message) {
        if(!ok) throw new Exception(button.AccessibleName+" / "+message);
    }

    [STAThread] static void Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var original=Cursor.Position;
        int tested=0;
        try {
            foreach(var scale in new[]{1f,1.25f,1.5f})
            foreach(var installed in new[]{false,true})
            using(var form=CreateWindow(scale,installed)) {
                form.Show();
                var rest=form.PointToScreen(new Point(8,8));
                Cursor.Position=rest;
                Application.DoEvents();
                var buttons=form.Controls.OfType<Button>().ToList();
                var theme=buttons.Single(b=>b.AccessibleName=="Сменить тему");
                foreach(var light in new[]{false,true}) {
                    if(light) theme.PerformClick();
                    Application.DoEvents();
                    foreach(var b in buttons) {
                        var before=Frame(b,Color.Black);
                        var expected=((Bitmap)form.BackgroundImage).GetPixel(b.Left,b.Top);
                        Check(BitConverter.ToInt32(before,0)==expected.ToArgb(),b,"incorrect background");
                        Cursor.Position=b.PointToScreen(new Point(b.Width/2,b.Height/2));
                        Application.DoEvents();
                        var over=Frame(b,Color.Magenta);
                        Check(over.SequenceEqual(Frame(b,Color.Lime)),b,"stale buffer");
                        Check(before.SequenceEqual(over)!=b.Enabled,b,"unexpected hover state");
                        Cursor.Position=rest;
                        Application.DoEvents();
                        Check(before.SequenceEqual(Frame(b,Color.White)),b,"hover trail");
                        tested++;
                    }
                }
            }
        } finally {Cursor.Position=original;}
        Console.WriteLine("OK: {0} hover and repaint cases",tested);
    }
}
