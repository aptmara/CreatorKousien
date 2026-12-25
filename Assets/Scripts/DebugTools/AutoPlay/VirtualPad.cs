#if UNITY_EDITOR || DEVELOPMENT_BUILD || AUTOPLAY
// ------------------------------------------------------------
// File		: VirtualPad.cs
// Summary	: 人の指に近い動きをする仮想ゲームパッド
//
// Notes	:
// - 使い終わったら Dispose で入力の設定を元に戻します。
// ------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Game.DebugTools.AutoPlay
{
    public enum Pad
    {
        A = GamepadButton.South,
        X = GamepadButton.West,
        Y = GamepadButton.North
    }

    public class VirtualPad : IDisposable
    {
        /// <summary>スティックを倒したい向き。実際のスティックは少し遅れて付いていく。</summary>
        public Vector2 Goal;
        /// <summary>A を押し続けて手を広げる。</summary>
        public bool Spread;

        private readonly Gamepad _pad;
        private readonly List<InputDevice> _disabled = new List<InputDevice>();
        private readonly Dictionary<Pad, float> _held = new Dictionary<Pad, float>();
        private readonly InputSettings.BackgroundBehavior _background;
        private Vector2 _stick;

        public VirtualPad()
        {
            // 窓が後ろにあっても動かし、本物のパッドやキーボードとは混ざらないようにする（終わったら戻す）
            // 窓が後ろにある間は InputSystem が機器を止めているので、止まっている機器も戻す対象に入れる
            bool focused = Application.isFocused;
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            try
            {
                foreach (var d in InputSystem.devices.ToArray())
                {
                    if (d.enabled || !focused)
                    {
                        TurnOff(d);
                    }
                }

                _pad = InputSystem.AddDevice<Gamepad>("AutoPlayPad");
                InputSystem.onDeviceChange += OnDeviceChange;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            try
            {
                if (_pad != null && _pad.added)
                {
                    InputSystem.RemoveDevice(_pad);
                }
            }
            finally
            {
                foreach (var d in _disabled.Where(d => d.added))
                {
                    InputSystem.EnableDevice(d);
                }

                _disabled.Clear();
                InputSystem.settings.backgroundBehavior = _background;
            }
        }

        private void TurnOff(InputDevice d)
        {
            _disabled.Add(d);
            InputSystem.DisableDevice(d);
        }

        // 途中でつないだ機器も止める
        private void OnDeviceChange(InputDevice d, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added && d != _pad)
            {
                TurnOff(d);
            }
        }

        public void Tap(Pad b)
        {
            _held[b] = .12f;
        }

        public void Neutral()
        {
            Goal = Vector2.zero;
            Spread = false;
        }

        public bool Pushing => Goal.sqrMagnitude > .04f;

        public void Tick(float dt)
        {
            // 向きは一定以上の速さでは回らず、倒し込みもなめらかにする
            float mag = Mathf.MoveTowards(_stick.magnitude, Goal.magnitude, dt * 7f);
            if (Goal.sqrMagnitude > .01f)
            {
                float to = Mathf.Atan2(Goal.y, Goal.x) * Mathf.Rad2Deg;
                float from = _stick.sqrMagnitude > .01f ? Mathf.Atan2(_stick.y, _stick.x) * Mathf.Rad2Deg : to;
                float a = Mathf.MoveTowardsAngle(from, to, dt * (Spread ? 300f : 520f)) * Mathf.Deg2Rad;
                _stick = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * mag;
            }
            else
            {
                _stick = _stick.normalized * mag;
            }

            var s = new GamepadState { leftStick = _stick };
            foreach (var b in _held.Keys.ToArray())
            {
                if (_held[b] > 0)
                {
                    s = s.WithButton((GamepadButton)b);
                }

                _held[b] -= dt;
            }

            if (Spread)
            {
                s = s.WithButton(GamepadButton.South);
            }

            InputSystem.QueueStateEvent(_pad, s);
        }
    }
}
#endif
