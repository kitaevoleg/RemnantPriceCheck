using System.Collections.Generic;

namespace RemnantPriceCheck;

public sealed record OverlaySnapshot(bool Visible, bool PanelOpen, bool Reading, IReadOnlyList<PricedRow> Rows, IReadOnlyList<OcrLineBox> DebugLines, double MeanBrightness, string StatusText);
