// 엔진(engine-rs)이 output.dll을 부르는 문. 엔진은 .NET이 아니라서, 여기 있는 함수들의 주소를 받아 간다.
// 글자는 UTF-16으로 주고받는다. 답이 글자인 것은 buf에 적고 길이를 돌려준다. 오류면 까닭을 buf에 적고 음수를 돌려준다.
using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

namespace TonekoNative {

public static unsafe class Bridge {
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)] delegate int DText(int what, IntPtr h, string a, char* buf, int cap);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)] delegate IntPtr DOpen(int kind, string name, int first, int rate, char* buf, int cap);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate double DNum(int what, IntPtr h);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int DWrite(IntPtr h, IntPtr data, int frames);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void DDo(int what, IntPtr h, double v);
    static readonly Delegate[] kept = { new DText(Text), new DOpen(Open), new DNum(Num), new DWrite(Write), new DDo(Do) };   // 지워지지 않게 붙들어 둔다

    public static int Start(string table) {
        IntPtr* to = (IntPtr*)ulong.Parse(table);
        for (int i = 0; i < kept.Length; i++) to[i] = Marshal.GetFunctionPointerForDelegate(kept[i]);
        return 0;
    }
    static Output At(IntPtr h) { return (Output)GCHandle.FromIntPtr(h).Target; }
    static int Put(string s, char* buf, int cap) { s = s ?? ""; int n = Math.Min(s.Length, cap); for (int i = 0; i < n; i++) buf[i] = s[i]; return n; }
    static int Bad(Exception e, char* buf, int cap) { return -1 - Put(e.Message, buf, cap); }

    static int Text(int what, IntPtr h, string a, char* buf, int cap) {
        try {
            switch (what) {
                case 0: return Put(string.Join("\n", Wasapi.List()), buf, cap);
                case 1: return Put(string.Join("\n", Asio.Drivers()), buf, cap);
                case 2: return Put(string.Join("\n", Asio.Channels(a)), buf, cap);
                case 3: return Put(Wasapi.DefaultId(), buf, cap);
                case 4: case 5: case 6: {   // 고른 장치가 샘플레이트마다 실제로 쓸 것. a: 이름, 줄바꿈, 샘플레이트들
                    string[] p = a.Split('\n'); int[] rates = p[1].Split(',').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                    return Put(string.Join(",", what == 6 ? Asio.Pick(p[0], rates) : Wasapi.Pick(p[0], what == 5, rates)), buf, cap);
                }
                case 10: return Put(At(h).Error, buf, cap);
                case 11: return Put(At(h).Format, buf, cap);
                case 12: return Put(At(h).Cuts, buf, cap);
                case 13: At(h).Shape(a); return 0;
                case 20: Rack.Open(a); return 0;
            }
            return 0;
        } catch (Exception e) { return Bad(e, buf, cap); }
    }
    static IntPtr Open(int kind, string name, int first, int rate, char* buf, int cap) {   // 0 공유, 1 독점, 2 ASIO
        try { return GCHandle.ToIntPtr(GCHandle.Alloc(kind == 2 ? (Output)new Asio(name, first, rate, true) : new Wasapi(name, kind == 1, rate))); }
        catch (Exception e) { int n = Put(e.Message, buf, cap - 1); buf[n] = '\0'; return IntPtr.Zero; }
    }
    static double Num(int what, IntPtr h) {
        try {
            switch (what) {
                case 0: return At(h).Heard;
                case 1: return At(h).Written;
                case 2: return At(h).Taken;
                case 3: return At(h).Quiet ? 1 : 0;
                case 4: return At(h).Error != null ? 1 : 0;
                case 5: return At(h).Rate;
                case 6: return At(h).Took();
                case 20: return Rack.Culprit();
                case 21: return Rack.Hung() ? 1 : 0;
            }
        } catch (Exception e) { Console.Error.WriteLine(e); }
        return 0;
    }
    static int Write(IntPtr h, IntPtr data, int frames) { try { return At(h).Write(data.ToInt64(), frames, 0); } catch (Exception e) { Console.Error.WriteLine(e); return 0; } }
    static void Do(int what, IntPtr h, double v) {
        try {
            switch (what) {
                case 0: At(h).Volume(v, false); break;
                case 1: At(h).Volume(v, true); break;
                case 2: At(h).Play(v != 0); break;
                case 3: At(h).Resume(); break;
                case 4: At(h).Pause(); break;
                case 5: At(h).Flush(); break;
                case 6: At(h).Close(); GCHandle.FromIntPtr(h).Free(); break;
                case 20: Rack.Arm((int)v); break;
                case 21: Rack.Close(); break;
            }
        } catch (Exception e) { Console.Error.WriteLine(e); }
    }
}
}
