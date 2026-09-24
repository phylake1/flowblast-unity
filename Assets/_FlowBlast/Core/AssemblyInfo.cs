using System.Runtime.CompilerServices;

// Testler, disariya kapali (internal) alanlara erisebilsin diye.
// Ornek: GameState.Budget oyun disindan degistirilemez ama testler senaryo kurmak icin ayarlayabilir.
[assembly: InternalsVisibleTo("FlowBlast.Core.Tests")]
