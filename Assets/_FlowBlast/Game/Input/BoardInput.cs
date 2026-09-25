using System;
using FlowBlast.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FlowBlast.Game
{
    /// <summary>
    /// Parmak (telefonda) veya fare (editorde) girdisini okur ve GameSession'a iletir.
    /// Hizli kaydirmalarda arada atlanan hucreleri kacirmamak icin iki kare arasini adim adim tarar.
    /// Dokunus bir arayuz ogesinin (buton, menu) uzerinde baslarsa o dokunus tamamen yok sayilir.
    /// </summary>
    public sealed class BoardInput : MonoBehaviour
    {
        /// <summary>Ekrana yeni dokunuldu (oyun bittiyse yeniden baslatmak icin kullanilir).</summary>
        public event Action PressStarted;

        private GameSession _session;
        private BoardView _view;
        private Func<bool> _canDraw;
        private bool _wasPressed;
        private bool _pressOnUi;
        private bool _hasLast;
        private Vector2 _lastLocal;

        public void Bind(GameSession session, BoardView view, Func<bool> canDraw)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _view = view ? view : throw new ArgumentNullException(nameof(view));
            _canDraw = canDraw ?? (() => true);
        }

        private void Update()
        {
            if (_session == null)
                return;

            Pointer pointer = Pointer.current;
            if (pointer == null)
                return;

            bool pressed = pointer.press.isPressed;

            if (pressed && !_wasPressed)
            {
                _hasLast = false;
                _pressOnUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!_pressOnUi)
                    PressStarted?.Invoke();
            }

            if (pressed)
            {
                if (!_pressOnUi && _canDraw())
                    Drag(pointer.position.ReadValue());
            }
            else if (_wasPressed)
            {
                if (!_pressOnUi && _canDraw())
                    _session.Release();
                else
                    _session.ClearPath();

                _hasLast = false;
                _pressOnUi = false;
            }

            _wasPressed = pressed;
        }

        private void Drag(Vector2 screenPos)
        {
            Vector2 local = _view.ScreenToLocal(screenPos);

            if (!_hasLast)
            {
                _lastLocal = local;
                _hasLast = true;
                Visit(local);
                return;
            }

            // Onceki kare ile bu kare arasini ceyrek hucre adimlarla tara
            float step = _view.CellSize * 0.25f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(_lastLocal, local) / step));
            for (int i = 1; i <= steps; i++)
                Visit(Vector2.Lerp(_lastLocal, local, i / (float)steps));

            _lastLocal = local;
        }

        private void Visit(Vector2 local)
        {
            if (_view.TryGetCellFromLocal(local, out CellPos cell))
                _session.MoveTo(cell);
        }
    }
}
