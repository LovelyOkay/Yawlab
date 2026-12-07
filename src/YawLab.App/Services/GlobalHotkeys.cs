using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace YawLab.Services
{
    public enum HotkeyAction
    {
        Record,
        Test,
        Add,
        Subtract,
        Verify,
        Reset,
        ToggleHud
    }

    public sealed class HotkeyBinding
    {
        public HotkeyAction Action { get; set; }
        public Key Key { get; set; }
        public bool Registered { get; set; }
        public int Error { get; set; }
        public int Id { get; set; }

        public string KeyText
        {
            get
            {
                switch (Key)
                {
                    case Key.F3: return "F3";
                    case Key.F4: return "F4";
                    case Key.F6: return "F6";
                    case Key.F7: return "F7";
                    case Key.F8: return "F8";
                    case Key.F9: return "F9";
                    case Key.F10: return "F10";
                    default: return Key.ToString();
                }
            }
        }
    }

    public sealed class GlobalHotkeys : IDisposable
    {
        private readonly IntPtr _hwnd;
        private readonly HwndSource _source;
        private readonly HwndSourceHook _hook;
        private readonly Dictionary<int, HotkeyAction> _actions = new Dictionary<int, HotkeyAction>();
        private readonly List<HotkeyBinding> _bindings = new List<HotkeyBinding>();
        private int _nextId = 0x5A01;

        public GlobalHotkeys(IntPtr hwnd)
        {
            _hwnd = hwnd;
            _hook = WndProc;
            _source = HwndSource.FromHwnd(hwnd);
            if (_source != null) _source.AddHook(_hook);
        }

        public event EventHandler<HotkeyAction> Pressed;

        public IReadOnlyList<HotkeyBinding> Bindings { get { return _bindings; } }

        public void RegisterDefaults()
        {
            UnregisterAll();
            Register(HotkeyAction.ToggleHud, Key.F3);
            Register(HotkeyAction.Record, Key.F4);
            Register(HotkeyAction.Test, Key.F6);
            Register(HotkeyAction.Add, Key.F7);
            Register(HotkeyAction.Subtract, Key.F8);
            Register(HotkeyAction.Verify, Key.F9);
            Register(HotkeyAction.Reset, Key.F10);
        }

        public HotkeyBinding Register(HotkeyAction action, Key key)
        {
            int id = _nextId++;
            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            bool ok = NativeMethods.RegisterHotKey(_hwnd, id, NativeMethods.MOD_NOREPEAT, vk);
            var binding = new HotkeyBinding
            {
                Action = action,
                Key = key,
                Id = id,
                Registered = ok,
                Error = ok ? 0 : Marshal.GetLastWin32Error()
            };
            _bindings.Add(binding);
            if (ok) _actions[id] = action;
            return binding;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                HotkeyAction action;
                if (_actions.TryGetValue(id, out action))
                {
                    var handler = Pressed;
                    if (handler != null) handler(this, action);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        public void UnregisterAll()
        {
            foreach (var binding in _bindings)
            {
                if (binding.Registered) NativeMethods.UnregisterHotKey(_hwnd, binding.Id);
            }
            _bindings.Clear();
            _actions.Clear();
        }

        public void Dispose()
        {
            UnregisterAll();
            if (_source != null && _hook != null) _source.RemoveHook(_hook);
        }
    }
}
