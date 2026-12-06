using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Bir oyun oturumu: tum kurallari bir araya getirir. Prototipteki controller.ts'in karsiligi.
    /// Gorsel katman sadece bu sinifla konusur:
    ///  - Girdi: StartNewGame, MoveTo (parmak hareketi), Release (parmak kalkti), StartNextRound.
    ///  - Cikti: olaylar (Updated, RoundStarted, Released, GameEnded, Tutorial*) ve okunabilir durum.
    /// Tur gecisini otomatik yapmaz: gorsel katman patlama animasyonlari bitince StartNextRound cagirir.
    ///
    /// Algoritma Config.Algorithm ile secilir:
    ///  - V1: kolay/orta/zor dongusu + hak tavani (web prototipiyle ayni).
    ///  - V2: maliyet egrisi (CostCurve) + RoundGeneratorV2, hak tavani yok, kombo serisi ve bonus hak (ComboTracker).
    ///
    /// Tutorial: egitim turunun 3 cizgisi sirayla ogretilir. Tutorial surerken sadece o adimin hedef
    /// hucreleri cizilebilir; yol hedefin tamamini kapsamadan birakilirsa hak harcanmaz, cizgi iptal olur.
    /// </summary>
    public sealed class GameSession
    {
        private readonly IScoreStorage _storage;
        private readonly DrawPath _path = new DrawPath();
        private readonly Predicate<CellPos> _tutorialAllow;
        private uint? _pendingSeed;
        private RoundGenerator _generator;
        private RoundGeneratorV2 _generatorV2;
        private ComboTracker _combo;
        private SeededRandom _rng;
        private readonly ISaveStorage _saves;
        private ReleaseResult _preview;
        private bool _previewDirty = true;

        /// <summary>Durum degisti; ekran yeniden cizilmeli.</summary>
        public event Action Updated;

        /// <summary>Yeni tur basladi (bloklar yerlesti).</summary>
        public event Action RoundStarted;

        /// <summary>Parmak birakildi ve cizgi cozumlendi.</summary>
        public event Action<ReleaseResult> Released;

        /// <summary>Hak bitti, oyun sona erdi.</summary>
        public event Action GameEnded;

        /// <summary>Tutorial'da yol hedefi tamamlamadan birakildi; hak harcanmadi.</summary>
        public event Action TutorialRejected;

        /// <summary>Tutorial'in son adimi da basariyla cizildi.</summary>
        public event Action TutorialCompleted;

        public GameConfig Config { get; }
        public GameState State { get; private set; }
        public RoundPlan Plan { get; private set; }
        public RoundKind Kind { get; private set; }

        /// <summary>V2 kurallari mi kullaniliyor?</summary>
        public bool IsV2 => Config.Algorithm == AlgorithmVersion.V2;

        /// <summary>V2: su anki kombo serisi (V1'de 0).</summary>
        public int ComboStreak => _combo?.Streak ?? 0;

        /// <summary>V2: su anki seri carpani (x1, x1.5, x2...). V1'de 1.</summary>
        public double ComboMultiplier => _combo != null ? _combo.ActiveMultiplier : 1.0;

        /// <summary>Kombo var mi (en az 1 temiz tur).</summary>
        public bool ComboActive => IsV2 && _combo != null && _combo.IsActive;

        /// <summary>Kombo sayisi (art arda temiz biten tur).</summary>
        public int ComboClears => _combo?.ClearCount ?? 0;

        /// <summary>V2: siradaki bonus hak esigi; esik kalmadiysa veya V1'de -1.</summary>
        public int NextComboThreshold => IsV2 && _combo != null ? _combo.NextThreshold : -1;

        /// <summary>Su an cizilmekte olan yol.</summary>
        public IReadOnlyList<CellPos> CurrentPath => _path.Cells;

        /// <summary>
        /// Cizilen yol simdi birakilsa ne olacagi (patlayacak hatlar, geri kazanilacak hak; V2'de bonus hak dahil).
        /// Yol bossa null. Gercek durumu degistirmez.
        /// </summary>
        public ReleaseResult Preview
        {
            get
            {
                if (_previewDirty)
                {
                    _preview = State == null || _path.IsEmpty
                        ? null
                        : ReleasePreview.Compute(State, _path.Cells, IsV2 ? _combo : null);
                    _previewDirty = false;
                }
                return _preview;
            }
        }

        /// <summary>Bu oyunun seed'i. Ayni seed ile baslayan oyun ayni turlari uretir (bug tekrari, gunluk challenge).</summary>
        public uint CurrentSeed { get; private set; }

        public int Best { get; private set; }
        public int Last { get; private set; }
        public bool NewBest { get; private set; }

        /// <summary>Tutorial suruyor.</summary>
        public bool TutorialActive { get; private set; }

        /// <summary>Tutorial'in kacinci adimindayiz (0'dan baslar).</summary>
        public int TutorialStep { get; private set; }

        /// <summary>Tutorial'in bu adiminda cizilmesi gereken yol; tutorial yoksa null.</summary>
        public IReadOnlyList<CellPos> TutorialTarget =>
            TutorialActive && Plan != null && TutorialStep < Plan.Strokes.Count ? Plan.Strokes[TutorialStep] : null;

        /// <summary>Son tur gecisinde tavana takilip puana cevrilen hak (V2'de her zaman 0).</summary>
        public int LastExcess { get; private set; }

        public bool IsOver => State != null && State.IsOver;

        /// <summary>Bu oyunda odullu reklamla devam hakki kullanildi mi? (Oyun basina 1 kez.)</summary>
        public bool Revived { get; private set; }

        /// <summary>Oyun bitti ve devam hakki henuz kullanilmadi mi?</summary>
        public bool CanRevive => IsOver && !Revived && !TutorialActive;

        /// <param name="seed">Verilirse ilk oyun bu seed ile baslar; verilmezse her oyun rastgele seed alir.</param>
        public GameSession(GameConfig config = null, IScoreStorage storage = null, uint? seed = null, ISaveStorage saves = null)
        {
            Config = config ?? new GameConfig();
            _storage = storage ?? new InMemoryScoreStorage();
            _pendingSeed = seed;
            _saves = saves;
            _tutorialAllow = IsTutorialCell;
            Best = _storage.LoadBest();
            Last = _storage.LoadLast();
        }

        /// <summary>Yeni oyun baslatir. Tutorial acikken ilk tur elle hazirlanmis egitim turudur.</summary>
        public void StartNewGame(bool tutorial = false, uint? seed = null)
        {
            CurrentSeed = seed ?? _pendingSeed ?? CreateRandomSeed();
            _pendingSeed = null;
            CreateGenerators(new SeededRandom(CurrentSeed));
            _combo = new ComboTracker(Config);

            State = new GameState(Config);
            _path.Clear();
            _previewDirty = true;
            NewBest = false;
            Revived = false;
            LastExcess = 0;
            TutorialActive = tutorial;
            TutorialStep = 0;
            Best = _storage.LoadBest();
            Last = _storage.LoadLast();

            if (tutorial)
            {
                Plan = Tutorial.CreatePlan();
                Kind = RoundKind.Easy;
                RoundGenerator.ApplyPlan(State, Plan);
                RoundStarted?.Invoke();
            }
            else
            {
                StartNextRound();
            }

            Updated?.Invoke();
        }

        /// <summary>
        /// Sonraki turu baslatir ve bloklari yerlestirir.
        /// V1: hak tavanini uygular, tur sirasindaki zorluga gore plan uretir.
        /// V2: hak tavani yok; maliyet egrisinden hedef maliyet ve cizgi sayisi alir. Tur o anki hakla her zaman
        /// cozulebilir dogar (hedef maliyet en fazla hak - 1); oyunu bitiren oyuncunun hatalaridir.
        /// </summary>
        public void StartNextRound()
        {
            EnsureStarted();

            // Tutorial sadece egitim turunu kapsar
            TutorialActive = false;

            int next = State.Round + 1;
            if (IsV2)
            {
                LastExcess = 0;
                int target = CostCurve.TargetCost(next, Config, _rng);
                int strokes = CostCurve.StrokesFor(next, Config, _rng);
                Plan = _generatorV2.Generate(State.Board, next, target, strokes, State.Budget);
                Kind = Plan.Kind;
            }
            else
            {
                // Zorluk tur sirasina bagli: kolay -> orta -> zor, ilerledikce sikisir.
                LastExcess = Difficulty.ApplyCeiling(State, next);
                Kind = Difficulty.KindForRound(next, Config);
                Plan = _generator.Generate(State.Board, State.Budget, Kind, next);
            }

            RoundGenerator.ApplyPlan(State, Plan);
            _path.Clear();
            _previewDirty = true;
            SaveProgress();

            RoundStarted?.Invoke();
            Updated?.Invoke();
        }

        /// <summary>Parmak bir hucreye geldi. Capraz gecislerde ara hucre otomatik denenir.</summary>
        public void MoveTo(CellPos pos)
        {
            EnsureStarted();

            if (_path.MoveTo(State, pos, TutorialActive ? _tutorialAllow : null))
            {
                _previewDirty = true;
                Updated?.Invoke();
            }
        }

        /// <summary>Cizilen yolu iptal eder (ornegin parmak tahtanin disina cikti).</summary>
        public void ClearPath()
        {
            if (_path.IsEmpty)
                return;

            _path.Clear();
            _previewDirty = true;
            Updated?.Invoke();
        }

        /// <summary>
        /// Parmak birakildi: cizgiyi cozumler. Bos yol, bitmis oyun veya tutorial'da eksik cizgide null doner.
        /// </summary>
        public ReleaseResult Release()
        {
            EnsureStarted();

            var path = new List<CellPos>(_path.Cells);
            _path.Clear();
            _previewDirty = true;

            if (State.IsOver || path.Count == 0)
            {
                Updated?.Invoke();
                return null;
            }

            if (TutorialActive && !MatchesTutorialTarget(path))
            {
                Updated?.Invoke();
                TutorialRejected?.Invoke();
                return null;
            }

            int budgetBefore = State.Budget;
            ReleaseResult result = ReleaseResolver.Resolve(State, path);
            if (IsV2)
            {
                ReleaseResolver.ApplyBudgetCap(State, budgetBefore, result.Path.Count);
                _combo.Apply(State, result);
            }

            bool tutorialFinished = false;
            if (TutorialActive)
            {
                TutorialStep++;
                if (TutorialStep >= Plan.Strokes.Count || result.RoundComplete)
                {
                    TutorialActive = false;
                    tutorialFinished = true;
                }
            }

            if (result.GameOver)
                Finish();
            SaveProgress();

            Released?.Invoke(result);
            if (tutorialFinished)
                TutorialCompleted?.Invoke();
            Updated?.Invoke();
            return result;
        }

        // ------------------------------------------------------------------
        // Kaldigi yerden devam
        // ------------------------------------------------------------------

        /// <summary>Kayitli, devam ettirilebilir bir oyun var mi? (Baska algoritmayla oynanmis kayit sayilmaz.)</summary>
        public bool HasSavedGame => _saves != null && GameSnapshot.TryParse(_saves.Load(), out GameSnapshot s) && IsCompatible(s);

        /// <summary>
        /// Kayitli oyunu yukler ve oradan devam eder. Kayit yoksa, bozuksa veya baska algoritmaya aitse
        /// false doner (yeni oyun baslatilmali).
        /// Uygulama tur bitip yeni tur baslamadan kapandiysa, devam ederken yeni tur hemen baslatilir.
        /// </summary>
        public bool ContinueSavedGame()
        {
            if (_saves == null || !GameSnapshot.TryParse(_saves.Load(), out GameSnapshot snap) || !IsCompatible(snap))
                return false;

            CurrentSeed = snap.Seed;
            _pendingSeed = null;
            CreateGenerators(new SeededRandom(snap.RngState));
            _combo = new ComboTracker(Config, snap.ComboStreak, snap.ComboStep);

            State = new GameState(Config)
            {
                Budget = snap.Budget,
                Score = snap.Score,
                Round = snap.Round,
                Strokes = snap.Strokes
            };
            for (int i = 0; i < snap.Cells.Length; i++)
                State.Board.Set(i % Config.BoardSize, i / Config.BoardSize, snap.Cells[i]);

            Kind = snap.Kind;
            Plan = null;
            Revived = snap.Revived;
            _path.Clear();
            _previewDirty = true;
            NewBest = false;
            LastExcess = 0;
            TutorialActive = false;
            TutorialStep = 0;
            Best = _storage.LoadBest();
            Last = _storage.LoadLast();

            if (State.Board.Count(CellType.Block) == 0)
            {
                StartNextRound();
            }
            else
            {
                RoundStarted?.Invoke();
                Updated?.Invoke();
            }
            return true;
        }

        /// <summary>Su anki durumun kaydi (oyun baslamadiysa null).</summary>
        public GameSnapshot CreateSnapshot()
        {
            if (State == null || _rng == null)
                return null;

            var cells = new CellType[State.Board.CellCount];
            for (int i = 0; i < cells.Length; i++)
                cells[i] = State.Board.Get(i % Config.BoardSize, i / Config.BoardSize);

            return new GameSnapshot
            {
                Seed = CurrentSeed,
                RngState = _rng.State,
                Round = State.Round,
                Budget = State.Budget,
                Score = State.Score,
                Strokes = State.Strokes,
                Kind = Kind,
                BoardSize = Config.BoardSize,
                Cells = cells,
                Algorithm = Config.Algorithm,
                ComboStreak = _combo?.Streak ?? 0,
                ComboStep = _combo?.BonusStep ?? 0,
                Revived = Revived
            };
        }

        /// <summary>Durum degistikce cagrilir: oyun bittiyse kaydi siler, tutorial'da kaydetmez.</summary>
        private void SaveProgress()
        {
            if (_saves == null || State == null || TutorialActive)
                return;

            if (State.IsOver)
                _saves.Clear();
            else
                _saves.Save(CreateSnapshot().Serialize());
        }

        /// <summary>Debug: hak ekler (negatif deger hak dusurur).</summary>
        public void AddBudget(int amount)
        {
            EnsureStarted();
            State.Budget += amount;
            _previewDirty = true;
            Updated?.Invoke();
        }

        /// <summary>Debug: ayni turu (taslar kalarak) yeniden uretir.</summary>
        public void RegenerateRound()
        {
            EnsureStarted();

            Board board = State.Board;
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (board.Get(x, y) == CellType.Block)
                        board.Set(x, y, CellType.Empty);
                }
            }

            State.Round -= 1;
            StartNextRound();
        }

        private void CreateGenerators(SeededRandom rng)
        {
            _rng = rng;
            _generator = new RoundGenerator(Config, _rng);
            _generatorV2 = new RoundGeneratorV2(Config, _rng);
        }

        private bool IsCompatible(GameSnapshot s)
        {
            return s.BoardSize == Config.BoardSize && s.Algorithm == Config.Algorithm;
        }

        private bool IsTutorialCell(CellPos pos)
        {
            IReadOnlyList<CellPos> target = TutorialTarget;
            if (target == null)
                return true;

            for (int i = 0; i < target.Count; i++)
            {
                if (target[i] == pos)
                    return true;
            }
            return false;
        }

        /// <summary>Yol, hedefin tum hucrelerini kapsiyor mu (yon onemli degil).</summary>
        private bool MatchesTutorialTarget(List<CellPos> path)
        {
            IReadOnlyList<CellPos> target = TutorialTarget;
            if (target == null)
                return true;
            if (path.Count != target.Count)
                return false;

            for (int i = 0; i < target.Count; i++)
            {
                if (!path.Contains(target[i]))
                    return false;
            }
            return true;
        }

        private void Finish()
        {
            State.IsOver = true;
            Last = State.Score;
            _storage.SaveLast(State.Score);

            if (State.Score > Best)
            {
                Best = State.Score;
                NewBest = true;
                _storage.SaveBest(Best);
            }

            GameEnded?.Invoke();
        }

        private void EnsureStarted()
        {
            if (State == null)
                throw new InvalidOperationException("Once StartNewGame cagrilmali.");
        }

        private static uint CreateRandomSeed()
        {
            return unchecked((uint)Guid.NewGuid().GetHashCode());
        }
    

        /// <summary>
        /// Devam etmede verilecek hak: tahtada en az bos hucresi olan satir/sutunu doldurmaya yetecek kadar (+1 pay),
        /// ReviveMinBonus ile ReviveMaxBonus arasinda. Boylece reklam izleyen oyuncu en az bir patlatma yapabilir.
        /// </summary>
        public int ReviveBonus()
        {
            EnsureStarted();
            Board board = State.Board;
            int best = int.MaxValue;

            for (int y = 0; y < board.Height; y++)
            {
                int empty = 0;
                for (int x = 0; x < board.Width; x++)
                    if (board.IsEmpty(x, y)) empty++;
                if (empty > 0 && empty < best) best = empty;
            }
            for (int x = 0; x < board.Width; x++)
            {
                int empty = 0;
                for (int y = 0; y < board.Height; y++)
                    if (board.IsEmpty(x, y)) empty++;
                if (empty > 0 && empty < best) best = empty;
            }

            int needed = best == int.MaxValue ? Config.ReviveMinBonus : best + 1;
            return Math.Max(Config.ReviveMinBonus, Math.Min(Config.ReviveMaxBonus, needed));
        }

        /// <summary>
        /// Odullu reklam sonrasi: biten oyunu hak ekleyerek kaldigi yerden surdurur. Oyun basina 1 kez.
        /// Rekor ve son skor Finish'te zaten kaydedildi; oyun tekrar bitince guncellenir.
        /// </summary>
        public bool Revive(int bonus)
        {
            if (!CanRevive || bonus <= 0)
                return false;

            Revived = true;
            State.IsOver = false;
            State.Budget += bonus;
            _path.Clear();
            _previewDirty = true;
            SaveProgress();
            Updated?.Invoke();
            return true;
        }
}
}
