using System;
using System.IO;
using RemnantPriceCheck;
using RemnantPriceCheck.Scanning;

void Check(bool ok,string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine("OK " + name);
}
var csv = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"../../../../rumours.csv"));
Check(Rumours.Parse(csv).Length == 24,"catalogue");
Check(Rumours.Parse(csv.Replace("Wild Roaming Free","\"Wild,.Roaming Free\""))[10].Rating=="D","quoted CSV");
try { Rumours.Parse("bad"); throw new Exception("accepted invalid data"); }
catch (InvalidDataException) { Console.WriteLine("OK invalid CSV"); }
Check(Rumours.Atlas("WORLD") && Rumours.Atlas("ATLAS") && !Rumours.Atlas("Inventory"),"gate");
RumourPanel Read(string name,string footer="Consumes") => Rumours.Detect([
    new("Uncharted Waters",100,10,250,30),new("Island Rumours",110,40,240,60),
    new("Outside",650,65,800,80),new(name,120,75,220,95),new("Unknown XYZ",110,110,220,130),
    new(footer,120,145,230,165),new("Expedition Logbook",110,175,250,195)]);
var first = Read("FaIlen Stasr");
Check(first.Rows.Length==2 && first.Rows[0].Rating=="S+" && first.Rows[1].Rating=="?","OCR and bounds");
Check(Read("Cold as ice","Requires").Rows[0].Map=="Frigid Bluffs","legacy footer");
Check(Rumours.Detect([new("Island Rumours",10,10,160,40),new("Fallen Stars",20,60,150,90)])==null,"missing footer");
var history = new RumourHistory();
history.Update(first);
Check(history.Update(Read("XYZ")).Rows[0].Rating=="S+","unknown hold");
Check(history.Update(Read("Olroth")).Rows[0].Rating=="S+","reject transient");
Check(history.Update(Read("Olroth")).Rows[0].Rating=="A","confirmed change");
Check(history.Update(null)!=null && history.Update(null)==null,"close");

Check(Rumours.Islands.Length==20 && System.Linq.Enumerable.Count(Rumours.Islands,r=>r.Kind=="Босс")==5,"20 islands and five bosses");
Check(Rumours.Resolve("Crazed Chieftain...").Map=="The Jade Isles" &&
    Rumours.Resolve("The last to fall...").Map=="Mournful Cliffside","new names");
Check(Rumours.Detect([new("The Jade Isles",10,10,160,40)],true)?.Opened==true,"opened map");
var photo = Rumours.Detect([
    new("ISLAND RUMOURS",282,260,630,295),
    new("Sulphite!",380,335,535,380),
    new("Wild roaming free...",280,416,630,461),
    new("Somethiw' fish\"...",300,504,610,550),
    new("REQUIRES:",342,600,570,640)]);
Check(photo?.Rows.Length==3 && photo.Rows[0].Map=="Scorched Cay" && photo.Rows[1].Map=="Lush Isle"
    && photo.Rows[2].Map=="Barren Atoll" && photo.Rows[2].Rating=="B+", "phone photo OCR");
foreach (string text in new[]{"Somethin’ fishy…","Somethiw' fish...","Somethiw’ ﬁshу…","Something Fishy"})
    Check(Rumours.Resolve(text).Map=="Barren Atoll",text);
Check(Rumours.Resolve("Something else").Rating=="?", "reject unrelated text");
var survey = new IslandSurvey();
RumourPanel Panel(params string[] names) => new(10,100,10,Array.ConvertAll(names,Rumours.Resolve),LayoutVerified:true);
void Twice(RumourPanel input)
{
    survey.Observe(input,input);
    survey.Observe(input,input);
}
var distorted = Panel("Snetbiwt fishå.,.","Wild roaming free...","Warm but risky...");
Twice(distorted);
Check(distorted.Rows[0].Map=="Barren Atoll" && distorted.Rows[0].Rating=="B+" &&
    survey.Count==3 && survey.Expeditions==3,"distorted first word and three islands");
Check(Rumours.Resolve("Snetbiwtﬁshä…").Map=="Barren Atoll" &&
    Rumours.Resolve("fish").Rating=="?" && Rumours.Resolve("Another fishy").Rating=="?" &&
    Rumours.Resolve("Snetbiwt fishing").Rating=="?" && Rumours.Resolve("Something fishing").Rating=="?", "fish clue safeguards");
survey = new();
var shot1 = Panel("$ulpWite!","Wild roaming free...","Somethin' fishy...");
Check(shot1.Rows[0].Map=="Scorched Cay" && Rumours.Resolve("It's Warm").Map!="Lush Isle","handwritten S and h");
Twice(shot1);
var shot2 = Panel("Warm but risky...","Somethin' fishy...","Sulphite!");
Twice(shot2);
var display = survey.Observe(shot2,shot2);
Check(display.Rows.Length==3 && display.Rows[0].Map=="Grazed Prairie" &&
    display.Earlier=="B Wild Roaming Free" && survey.Count==4,"history separate from current rows");
survey = new();
var low = Panel("Sulphite","Unknown Ruins");
Twice(low);
Twice(low);
survey.Observe(null,low);
Twice(low);
Check(survey.Count==2 && survey.Stale==0 && survey.Advice=="Сканировать ещё","stable frames and brief miss");
survey.Observe(null,null);
Twice(low);
Check(survey.Stale==1 && survey.Advice=="Пропустить","short list reconfirmed");
Twice(Panel("Sulphite","Something Fishy","Unknown Ruins"));
Check(survey.Count==3 && survey.Stale==0 && survey.Advice=="Сканировать ещё","new island resets repeats");
Twice(Panel("Bleak and Awful","Wild Roaming Free","Unknown Ruins"));
Check(survey.Expeditions==5 && survey.Advice=="Открыть","expedition threshold");
survey = new();
Twice(Panel("Unknown XYZ"));
Check(survey.Count==0 && survey.Stale==0,"ignore unknown");
Twice(Panel("Cold as ice"));
Check(survey.Count==1 && survey.Advice=="Открыть","tier threshold");

Check(Rumours.Resolve("Snetbiw' fishlå...").Map=="Barren Atoll" &&
    Rumours.Resolve("It's at least...").Map=="Sloughed Gully","fish and omitted dry");
Check(Rumours.Resolve("Waru but riskia...").Map=="Grazed Prairie" &&
    Rumours.Resolve("Uwkwoww ruiws...").Map=="Exhumed Ruins","handwritten strokes");
Check(MainWindow.CursorArea(new(-1920,0,1920,1080),new(-2,200))==new System.Drawing.Rectangle(-1080,0,1080,1080),"monitor edge");
Check(RumourStripReader.Combine(["Uwkywww miws","luwhwww miws"]).Map=="Exhumed Ruins","two distorted readings");
Check(RumourStripReader.Combine(["Uwkywww miws"]).Rating=="?","weak reading needs confirmation");
var latest = Panel("UwkM.oww miws...","$ouetww' fishv...","Bleak and awful...");
Check(latest.Rows[0].Map=="Exhumed Ruins" && latest.Rows[1].Map=="Barren Atoll" &&
    latest.Rows[2].Map=="Bleached Shoals","three rows from latest photo");
var estimated = Rumours.Locate([new("Use a logbook to chart the area",130,300,555,330),
    new("Requires:",295,567,435,589)]);
Check(estimated!=null && Math.Abs(estimated.Value.Header.CenterY-365)<6,"pale tab fallback");
Check(RumourStripReader.Combine(["Sulphite","Cold as ice"]).Rating=="?","reject tie");
Check(RumourStripReader.Combine(["Sulphite","Cold as ice","Sulphite!"]).Map=="Scorched Cay","resolve disagreement");
if (Array.IndexOf(args,"--ocr") >= 0)
{
    var bitmap = new System.Drawing.Bitmap(600,360);
    using var graphics = System.Drawing.Graphics.FromImage(bitmap);
    graphics.Clear(System.Drawing.Color.Black);
    using var font = new System.Drawing.Font("Arial",20);
    int y = 10;
    foreach (string line in new[]{"ISLAND RUMOURS","Fallen Stars","Cold as ice","Consumes","Expedition Logbook"})
    {
        graphics.DrawString(line,font,System.Drawing.Brushes.White,110,y);
        y += 60;
    }
    var bits = bitmap.LockBits(new System.Drawing.Rectangle(0,0,600,360),
        System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    byte[] pixels = new byte[600*360*4];
    System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);
    bitmap.UnlockBits(bits);
    var ocr = new RemnantPriceCheck.Ocr.OcrService("en-US");
    var image = new RemnantPriceCheck.Capture.BgraImage(600,360,pixels);
    RemnantPriceCheck.Capture.ImageProcessor.Invert(image);
    var lines = await ocr.RecognizeAsync(image,1,0);
    foreach (var line in lines) Console.WriteLine(line.Text);
    var panel = Rumours.Detect(lines);
    Check(panel?.Rows.Length==2 && panel.Rows[0].Rating=="S+" && panel.Rows[1].Rating=="A+","Windows OCR");
    panel.Rows[0] = Rumours.Resolve("???");
    await MainWindow.RetryRumourRows(ocr,image,panel,default);
    Check(panel.Rows[0].Map=="Moor of Fallen Skies","Windows OCR crop retry");
    graphics.Clear(System.Drawing.Color.Wheat);
    y = 81;
    foreach (string line in new[]{"End of the circle","Something Fishy","It's dry at least"})
    {
        graphics.DrawString(line,font,System.Drawing.Brushes.Black,300-graphics.MeasureString(line,font).Width/2,y);
        y+=67;
    }
    bits = bitmap.LockBits(new System.Drawing.Rectangle(0,0,600,360),
        System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);
    bitmap.UnlockBits(bits);
    RemnantPriceCheck.Capture.ImageProcessor.Invert(image);
    var isolated = await RumourStripReader.Read(ocr,image,[
        new("Island Rumours",165,20,435,44),new("Requires:",215,280,385,304)],default);
    foreach (var row in isolated.Rows) Console.WriteLine(row.Name);
    Check(isolated.Rows.Length==3 && isolated.Rows[0].Map=="Sprawling Jungle" &&
        isolated.Rows[1].Map=="Barren Atoll" && isolated.Rows[2].Map=="Sloughed Gully","strip OCR without any full-frame text rows");
    Array.Fill(pixels,(byte)38,600*4*205,600*4*72);
    var shorter = await RumourStripReader.Read(ocr,image,[
        new("Island Rumours",165,20,435,44),new("Consumes",215,280,385,304)],default);
    Check(shorter?.Rows.Length==2 && shorter.Rows[1].Map=="Barren Atoll","blank third strip ignored");
    var noTab = await RumourStripReader.Read(ocr,image,[
        new("Use a logbook to chart the area",65,-35,535,-15),new("Requires:",215,280,385,304)],default);
    Check(noTab?.Rows.Length==2 && noTab.Rows[0].Map=="Sprawling Jungle" &&
        noTab.Rows[1].Map=="Barren Atoll","strip OCR without tab");
}
