using System.Collections;
using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyundaki anlari ses ve titresime cevirir. Oyun kurallari ve gorsel katman bundan habersizdir;
    /// bu bilesen sadece onlarin olaylarini dinler.
    ///
    ///  An                         Ses                                Titresim
    ///  Cizgiye hucre eklendi      tik, cizgi uzadikca nota yukselir  cok hafif tik
    ///  Geri alindi                daha kisik tik                     cok hafif tik
    ///  Birakildi, patlama yok     tok yerlesme sesi                  hafif
    ///  Satir/sutun patladi        hat basina sirayla pop             agir
    ///  Kombo (2+ hat)             pop + parlama                      agir, uclu vurus
    ///  Tur tamamlandi             yukselen can arpeji                basari + agir vurus
    ///  Tahta tamamen bos          yukselen can arpeji                ritmik agir vuruslar + basari
    ///  Oyun bitti                 alcalan uc nota                    hata
    ///  Arayuz butonu              klik                               hafif
    /// </summary>
    public sealed class FeedbackDirector : MonoBehaviour
    {
        [Tooltip("Kombo'daki ardisik titresim vuruslari arasindaki sure.")]
        [SerializeField, Min(0f)] private float comboSecondHitDelay = 0.09f;
        [Tooltip("Oyun bitti sesinin patlama/yerlesme sesinden sonra baslama gecikmesi.")]
        [SerializeField, Min(0f)] private float gameOverDelay = 0.3f;
        [Tooltip("Tahta tamamen bosalinca ritmik vuruslar arasindaki sure.")]
        [SerializeField, Min(0.02f)] private float allClearBeat = 0.1f;
        [SerializeField, Min(1)] private int allClearBeats = 4;

        private GameSession _session;
        private BoardView _board;
        private GameHud _hud;
        private SfxPlayer _sfx;
        private int _lastPathLength;

        public void Bind(GameSession session, BoardView board, GameHud hud, SfxPlayer sfx)
        {
            Unbind();

            _session = session;
            _board = board;
            _hud = hud;
            _sfx = sfx;

            if (_session != null)
            {
                _session.Updated += OnUpdated;
                _session.Released += OnReleased;
                _session.TutorialRejected += OnTutorialRejected;
            }
            if (_board != null)
                _board.ClearFinished += OnClearFinished;
            if (_hud != null)
            {
                _hud.ButtonClicked += OnButtonClicked;
                _hud.LessonTick += OnLessonTick;
            }
        }

        /// <summary>Acilis ekranindaki butonlar icin ses ve titresim.</summary>
        public void BindMenu(MainMenu menu)
        {
            if (menu != null)
                menu.ButtonClicked += OnButtonClicked;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session != null)
            {
                _session.Updated -= OnUpdated;
                _session.Released -= OnReleased;
                _session.TutorialRejected -= OnTutorialRejected;
            }
            if (_board != null)
                _board.ClearFinished -= OnClearFinished;
            if (_hud != null)
            {
                _hud.ButtonClicked -= OnButtonClicked;
                _hud.LessonTick -= OnLessonTick;
            }

            _session = null;
            _board = null;
            _hud = null;
        }

        private void OnUpdated()
        {
            int length = _session.CurrentPath.Count;
            if (length > 0 && length != _lastPathLength)
            {
                _sfx.Tick(length, length < _lastPathLength);
                Haptics.Play(HapticType.Selection);
            }
            _lastPathLength = length;
        }

        private void OnReleased(ReleaseResult result)
        {
            // Birakmanin ardindan gelen Updated'da yol 0 olur; tik calmasin
            _lastPathLength = 0;

            if (result.ClearedCells.Count > 0)
            {
                int lines = result.ClearedRows.Count + result.ClearedColumns.Count;
                _sfx.Pop(lines, result.IsCombo);

                // Tek vurus: patlama basina fazla titresim yorucuydu
                Haptics.Play(HapticType.Medium);
            }
            else
            {
                _sfx.Thud();
                Haptics.Play(HapticType.Light);
            }

            if (result.GameOver)
            {
                _sfx.GameOver(gameOverDelay);
                StartCoroutine(PlayHapticLater(HapticType.Failure, gameOverDelay));
            }
        }

        /// <summary>Tutorial'da cizgi eksik birakildi: hafif sallanti ve uyari titresimi, hak harcanmaz.</summary>
        private void OnTutorialRejected()
        {
            if (_board != null)
                _board.Shake(0.12f);
            _sfx.Thud();
            Haptics.Play(HapticType.Warning);
        }

        private void OnClearFinished(ReleaseResult result)
        {
            if (!result.RoundComplete || result.GameOver)
                return;

            _sfx.Chime();

            // V2: her tur temizlenir; titresim sade. Guclu titresim yalnizca +1 hak kutlamasinda.
            if (_session != null && _session.IsV2)
            {
                Haptics.Play(result.ComboBonusBudget > 0 ? HapticType.Success : HapticType.Light);
                return;
            }

            bool allClear = false;
            if (_session != null && _session.State != null)
            {
                Board b = _session.State.Board;
                allClear = b.Count(CellType.Rock) == 0 && b.Count(CellType.Block) == 0;
            }

            if (allClear)
            {
                StartCoroutine(AllClearHaptics());
            }
            else
            {
                Haptics.Play(HapticType.Success);
                StartCoroutine(PlayHapticLater(HapticType.Heavy, 0.12f));
            }
        }

        /// <summary>Tahta tamamen bos: ritmik agir vuruslar, sonunda basari.</summary>
        private IEnumerator AllClearHaptics()
        {
            for (int i = 0; i < allClearBeats; i++)
            {
                Haptics.Play(HapticType.Heavy);
                yield return new WaitForSeconds(allClearBeat);
            }
            yield return new WaitForSeconds(allClearBeat * 0.5f);
            Haptics.Play(HapticType.Success);
        }

        /// <summary>Hak anlatiminda sayi degisti: artarken yukselen, azalirken alcalan tik.</summary>
        private void OnLessonTick(int value, bool increased)
        {
            _sfx.Tick(Mathf.Max(1, value), !increased);
            Haptics.Play(HapticType.Selection);
        }

        private void OnButtonClicked()
        {
            _sfx.Click();
            Haptics.Play(HapticType.Light);
        }

        private static IEnumerator PlayHapticLater(HapticType type, float delay)
        {
            yield return new WaitForSeconds(delay);
            Haptics.Play(type);
        }
    }
}
