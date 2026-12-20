// C# 7.3, Cuphead.exe GOG 1.3.4 x64, Unity 2017.4.9f1 input tests on .NET 10.
using System;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;

// The game-independent part of RemoteInput needs only numeric helpers and the two clocks.
namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public static Vector2 zero { get { return new Vector2(); } }
        public Vector2(float x, float y) { this.x=x; this.y=y; }
    }

    public static class Mathf
    {
        public static int RoundToInt(float value) { return (int)Math.Round(value, MidpointRounding.ToEven); }
        public static float Clamp(float x, float min, float max) { return Math.Max(min,Math.Min(max,x)); }
        public static float Clamp01(float value) { return Clamp(value,0f,1f); }
    }

    public static class Time
    {
        public static bool inFixedTimeStep;
        public static int frameCount;
        public static float unscaledTime, fixedTime;
    }
}

internal static class ControllerChecks
{
    private const int Dash=7;
    private static int checks;
    private static void Require(bool result,string message)
    {
        if(!result)throw new Exception(message);
        checks++;
    }

    private static byte[] Encode(PadState value,byte[] counters=null)
    {
        var w=new NetWriter();
        value.Write(w,counters);
        return w.ToArray();
    }

    private static void Decode(PadState state,byte[] packet)
    {
        var r=new NetReader(packet,0,packet.Length);
        state.Read(r);
        Require(r.Remaining==0,"Input packet has trailing bytes");
    }

    private static void Reject(PadState state,byte[] packet)
    {
        byte[] previous=Encode(state);
        try { Decode(state,packet); }
        catch(FormatException)
        {
            Require(Convert.ToBase64String(previous)==Convert.ToBase64String(Encode(state)),
                "Invalid packet changed the previously accepted input");
            return;
        }
        throw new Exception("Bad controller packet accepted");
    }

    private static void Modes()
    {
        Require(PadState.ActionCount==27,"Recheck unused input bits after a game update");
        var decoded=new PadState();
        var taps=new byte[PadState.ActionCount];
        for(int j=0;j<taps.Length;j++)taps[j]=(byte)(255-j);
        for(int mode=3;mode>=0;mode--)
        {
            bool aim=(mode&1)!=0, dash=(mode&2)!=0;
            for(int action=0;action<PadState.ActionCount;action++)
            {
                var pad=new PadState {Held=1u<<action,MouseAim=aim,MouseDash=dash,
                                     MouseViewport=new Vector2(.25f,.75f)};
                pad.Axes[0]=-1;pad.Axes[1]=1;
                byte[] bytes=Encode(pad,taps);
                Require(bytes.Length==(mode==0?36:40),"Changed protocol 11 packet size");
                Require(bytes[35]==(mode==0?0:1),"Wrong pointer presence bit");
                Require((bytes[3]&24)==(dash?(aim?8:16):0),"Wrong cursor dash flags");
                Decode(decoded,bytes);
                Require(decoded.MouseAim==aim && decoded.MouseDash==dash,"Modes were mixed");
                Require(decoded.Held==pad.Held && decoded.Presses[action]==taps[action],
                        "Pointer flag overwrote a button or a press count");
                Require(decoded.Axes[0]==-1 && decoded.Axes[1]==1,"Movement changed");
                float x=mode==0?0:.25f, y=mode==0?0:.75f;
                Require(Math.Abs(decoded.MouseViewport.x-x)<.00002f &&
                        Math.Abs(decoded.MouseViewport.y-y)<.00002f,"Stale or inaccurate pointer");
            }
        }
        var before=new PadState { Held=4, MouseDash=true, MouseViewport=new Vector2(1.1f,-.1f) };
        byte[] packet=Encode(before);
        Decode(decoded,packet);
        Require(decoded.MouseViewport.x==1 && decoded.MouseViewport.y==0,"Outside viewport");
        for(int size=0;size<packet.Length;size++)
        {
            byte[] truncated=new byte[size];
            Array.Copy(packet,truncated,size);
            Reject(decoded,truncated);
        }
        var noPoint=Encode(new PadState());
        noPoint[3]=8;Reject(decoded,noPoint);
        noPoint[3]=16;Reject(decoded,noPoint);
        packet[3]=24;Reject(decoded,packet);
        packet[3]=0;packet[35]=2;Reject(decoded,packet);
        packet[35]=0;Reject(decoded,packet);
        Reject(decoded,new byte[41]);
    }

    private static void Frames()
    {
        var pad=new VirtualPad();
        var state=new PadState {MouseDash=true, MouseViewport=new Vector2(.9f,.1f)};
        Decode(pad.Latest,Encode(state));
        Time.frameCount=1;Time.unscaledTime=.1f;
        Require(!pad.AnyButton() && !pad.AnyButtonDown(),"Mouse mode alone pressed a button");
        Time.inFixedTimeStep=true;
        Require(!pad.ButtonDown(Dash),"Unexpected physics input");
        state.Presses[Dash]++;
        Decode(pad.Latest,Encode(state));
        Time.inFixedTimeStep=false;Time.frameCount++;Time.unscaledTime+=.015f;
        Require(pad.ButtonDown(Dash) && pad.ButtonDown(Dash),"Lost short press during Update");
        Time.inFixedTimeStep=true;Time.fixedTime+=.02f;
        Require(pad.ButtonDown(Dash) && pad.Button(Dash),"Update consumed the physics dash");
        Time.fixedTime+=.02f;
        Require(!pad.ButtonDown(Dash) && pad.ButtonUp(Dash),"Repeated dash or missed release");
        state.Presses[Dash]++;
        Decode(pad.Latest,Encode(state));
        Time.unscaledTime+=1f;Time.fixedTime+=.02f;
        Require(!pad.ButtonDown(Dash),"Replayed a short tap after a long pause");
        pad.Latest.Held=1u<<Dash;pad.Latest.Axes[0]=1;
        pad.Reset();
        Require(!pad.Latest.MouseDash && !pad.Latest.MouseAim && pad.Axis(0)==0 &&
                !pad.AnyButtonDown() && !pad.AnyButton(),"Input survived a seat reset");
    }

    public static void Main()
    {
        Modes();Frames();
        Console.WriteLine("PASS controller packets, four pointer modes, 27 actions, rejected packets, two clocks and reset. Checks = "+checks);
    }
}
