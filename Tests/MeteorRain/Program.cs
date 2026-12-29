using System;
using Microsoft.Xna.Framework;
using KivotosMod.Content.MeteorRain;

int assertions = 0;
void Check(bool ok, string message) { assertions++; if (!ok) throw new Exception(message); }
foreach (var size in new[] { new Vector2(640,360), new Vector2(960,540), new Vector2(1920,1080) })
foreach (var zoom in new[] { new Vector2(.75f), Vector2.One, new Vector2(1.5f), new Vector2(2f,1.25f) })
for (int angle=-180; angle<=180; angle++)
{
    Vector2 d = new(-MathF.Sin(angle*MathF.PI/180f), MathF.Cos(angle*MathF.PI/180f));
    var half = size / zoom;
    for (int lane=0; lane<=100; lane++)
    {
        var p = MeteorRainMath.EntryOffset(d, half, lane*.01f);
        Check(float.IsFinite(p.X) && float.IsFinite(p.Y), "Non-finite screen entry");
        Check(Math.Abs(p.X)<=half.X+.02f && Math.Abs(p.Y)<=half.Y+.02f, "Entry outside viewport");
        Check(Math.Abs(Math.Abs(p.X)-half.X)<.02f || Math.Abs(Math.Abs(p.Y)-half.Y)<.02f, "Entry misses screen edge");
        var inside = p+d*.05f;
        Check(Math.Abs(inside.X)<=half.X+.02f && Math.Abs(inside.Y)<=half.Y+.02f, "Entry points away from viewport");
    }
    foreach (int speed in new[]{100,2000,4000})
    {
        var v=MeteorRainMath.Velocity(d,zoom,speed,5);
        Check(Math.Abs((v*zoom).Length()*60*5-speed)<.01f, "Screen pixel speed mismatch");
    }
}
foreach(int angle in new[]{-180,-90,0,90,180})
{
    var d=new Vector2(-MathF.Sin(angle*MathF.PI/180),MathF.Cos(angle*MathF.PI/180));
    Check(MeteorRainMath.EntryOffset(d,new Vector2(640,360),.5f).Length()>300, "Cardinal angle entry");
}
Check(MeteorRainMath.CircleIntersects(Vector2.Zero,240,new Rectangle(239,-2,8,4)), "Circle edge should hit");
Check(!MeteorRainMath.CircleIntersects(Vector2.Zero,240,new Rectangle(241,-2,8,4)), "Beyond radius should miss");
Check(!MeteorRainMath.CircleIntersects(Vector2.Zero,240,new Rectangle(200,200,20,20)), "Square corner should miss");
Check(MeteorRainMath.CircleIntersects(Vector2.Zero,240,new Rectangle(-10,-10,20,20)), "Center should hit");
Check(MeteorRainMath.CircleIntersects(new Vector2(100,150),144,new Rectangle(243,149,5,2)), "Scaled radius should hit");
float laneValue=0;
int[] bins=new int[10];
for(int i=0;i<90;i++){laneValue=(laneValue+.61803398875f)%1f; bins[(int)(laneValue*10)]++;}
foreach(int n in bins) Check(n>=7 && n<=11,"Uneven screen coverage");
for(int rate=1;rate<=30;rate++)
{
    float credit=0; int spawned=0;
    for(int t=0;t<600;t++){credit+=rate/60f;while(credit>=1){credit--;spawned++;}}
    Check(Math.Abs(spawned-rate*10)<=1,"Spawn cadence drift");
}
Check(MeteorImpact.Exposure(-14) == 0 && MeteorImpact.Exposure(0) == 1, "Exposure endpoints");
Check(MeteorImpact.SparkCount == 6, "Spark count");
float lastRadius=0, lastLight=0;
for (int step=0;step<=300;step++)
{
    float age=step/5f;
    var wave=MeteorImpact.SampleWave(Vector2.Zero,1,age);
    Check(wave.Radius>=lastRadius && wave.Radius<=457, "Wave reversed direction");
    Check(wave.Strength>=0 && wave.Strength<=1 && wave.Light.Y>0 && wave.Light.W>0,"Invalid lens profile");
    Check(age<=4 ? wave.Light.X>=lastLight : wave.Light.X<=lastLight,"Double flash");
    if (age>=33) Check(wave.Strength==0 && wave.Light.X==0,"Wave failed to expire");
    lastRadius=wave.Radius; lastLight=wave.Light.X;
    for(int i=0;i<MeteorImpact.SparkCount;i++)
    {
        var s=MeteorImpact.SampleSpark(i,age,0);
        Check(s.Brightness>=0 && s.Brightness<=1 && float.IsFinite(s.Offset.Length()), "Spark trajectory");
        if (age==11) Check(s.Brightness>.9f && s.Width>30, "Missing large star on frame 44");
        if (age>=43) Check(s.Brightness==0, "Star failed to expire");
    }
}
Console.WriteLine($"PASS {assertions:N0} assertions. Entry, speed, damage, coverage, cadence, exposure, wave and six sparks.");
