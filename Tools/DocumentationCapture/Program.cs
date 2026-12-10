using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Apteka.Core;
using Apteka.Desktop;

// Exports the actual WPF visuals at 192 dpi. Cursor and other desktop windows
// cannot enter the image. Use only a separate demonstration database.
internal static class Program {
 static MainWindow window=null!;static string output="";
 static object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,args);
 static void Set(string name,object value)=>typeof(MainWindow).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(window,value);
 static void Save(Window w,string file){w.UpdateLayout();var visual=(FrameworkElement)w.Content;var bitmap=new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth*2),(int)Math.Ceiling(visual.ActualHeight*2),192,192,PixelFormats.Pbgra32);var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen()){dc.DrawRectangle(w.Background??Brushes.White,null,new Rect(0,0,visual.ActualWidth,visual.ActualHeight));}bitmap.Render(drawing);bitmap.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(output,file+".png"));encoder.Save(stream);}
 static async Task Settle(){await window.Dispatcher.InvokeAsync(()=>window.UpdateLayout(),DispatcherPriority.ApplicationIdle);await Task.Delay(250);}
 static async Task ModalAction(Action action,string file){var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};timer.Tick+=(_,_)=>{timer.Stop();var dialog=window.OwnedWindows.Cast<Window>().Last();Save(dialog,file);dialog.Close();};timer.Start();action();await Settle();}
 static Task Modal(string method,string file,params object[] args)=>ModalAction(()=>Call(method,args),file);
 static Button? FindButton(DependencyObject node,string caption){if(node is Button b&&b.Content?.ToString()==caption)return b;for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){var found=FindButton(VisualTreeHelper.GetChild(node,i),caption);if(found!=null)return found;}return null;}
 [STAThread] static void Main(string[] args){
  if(args.Length!=1||!(Environment.GetEnvironmentVariable("APTEKA_CONNECTION")??"").Contains("Documentation_20261210"))throw new InvalidOperationException("Pass an output folder and use the separate Documentation_20261210 database.");
  output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);var app=new Application();var ns=System.Xml.Linq.XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");var resources=System.Xml.Linq.XDocument.Load(Path.Combine(AppContext.BaseDirectory,"StylesSource.xml")).Root!.Element(ns+"Application.Resources")!;resources.Name=ns+"ResourceDictionary";resources.SetAttributeValue(System.Xml.Linq.XNamespace.Xmlns+"x","http://schemas.microsoft.com/winfx/2006/xaml");app.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Parse(resources.ToString());window=new MainWindow{Width=1380,Height=900};
  window.Loaded+=async(_,_)=>{try{
   await Settle();Save(window,"01_catalog");var svc=new Service(new Store());
   Set("user",svc.Login("pokupatel","AptekaBuyer2026!"));Call("Refresh");await Settle();
   Set("query","вещество 3");Call("Refresh");await Settle();Save(window,"02_search");
   Set("query","");Call("Refresh");await Settle();var cart=(List<BasketItem>)typeof(MainWindow).GetField("cart",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(window)!;cart.Add(new(1,1,115));cart.Add(new(3,2,145));await Modal("Basket","03_basket");cart.Clear();Call("Refresh");
   window.Height=650;Call("OpenTab","orders");await Settle();Save(window,"04_buyer_orders");await Modal("ShowOrder","05_order",svc.Orders(svc.Login("pokupatel","AptekaBuyer2026!")).First());
   Set("user",svc.Login("sotrudnik","AptekaStaff2026!"));Call("Refresh");await Settle();Save(window,"06_staff_orders");window.Height=800;Call("OpenTab","stocks");await Settle();Save(window,"07_stocks");await Modal("StockControl","08_stock_control");window.Height=700;Call("OpenTab","reports");await Settle();Save(window,"09_report");
   await ModalAction(()=>FindButton(window,"Просмотр и печать")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),"10_print_preview");
   window.Height=650;Set("user",svc.Login("admin","AptekaAdmin2026!"));Call("Refresh");await Settle();Save(window,"11_admin");window.Height=700;Call("OpenTab","admin");await Settle();Save(window,"12_dictionaries");
   File.WriteAllText(Path.Combine(output,"capture.txt"),"Actual WPF controls, 192 dpi, no mouse cursor. Separate SQL demonstration database. "+DateTime.Now.ToString("O"));
  }catch(Exception e){File.WriteAllText(Path.Combine(output,"error.txt"),e.ToString());}finally{app.Shutdown();}};
  app.Run(window);
 }
}
