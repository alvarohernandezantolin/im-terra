using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using IMTerra.Cad;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Vistas previas de los diálogos de opciones: muestran, sobre fondo de espacio modelo, cómo quedará
    /// el resultado con los valores actuales (se redibujan al cambiar cualquier opción).
    /// </summary>
    public static partial class Previews
    {
        public static readonly Color Background = Color.FromArgb(33, 40, 48);
        static readonly Color Faint = Color.FromArgb(70, 82, 94);
        static Dictionary<string, Color> _layerColors;

        /// <summary>Dibujante para el tipo de opciones, o null si no tiene vista previa.</summary>
        public static Action<Graphics, Rectangle, object> For(Type t)
        {
            // Dibujo de muestra + cotas de medida y ficha con los valores de todos los parámetros
            if (t == typeof(LabelOptions)) return Wrap((g, r, o) => { Labels(g, r, (LabelOptions)o); LabelsInfo(g, r, (LabelOptions)o); });
            if (t == typeof(SpotOptions)) return Wrap((g, r, o) => { Spots(g, r, (SpotOptions)o); SpotsInfo(g, r, (SpotOptions)o); });
            if (t == typeof(TrackSettings)) return Wrap((g, r, o) => { Track(g, r, (TrackSettings)o); TrackInfo(g, r, (TrackSettings)o); });
            if (t == typeof(PointDrawOptions)) return Wrap((g, r, o) => { Points(g, r, (PointDrawOptions)o); PointsInfo(g, r, (PointDrawOptions)o); });
            if (t == typeof(ContourOptions)) return Wrap((g, r, o) => { Contours(g, r, (ContourOptions)o); ContoursInfo(g, r, (ContourOptions)o); });
            if (t == typeof(SurfaceCreateOptions)) return Wrap((g, r, o) => SurfaceCreate(g, r, (SurfaceCreateOptions)o));
            if (t == typeof(SurfaceDrawOptions)) return Wrap((g, r, o) => SurfaceDraw(g, r, (SurfaceDrawOptions)o));
            if (t == typeof(LongProfileOptions)) return Wrap((g, r, o) => LongProfile(g, r, (LongProfileOptions)o));
            if (t == typeof(CrossOptions)) return Wrap((g, r, o) => Cross(g, r, (CrossOptions)o));
            if (t == typeof(ImageOptions)) return Wrap((g, r, o) => ImagePreview(g, r, (ImageOptions)o));
            if (t == typeof(GridOptions)) return Wrap((g, r, o) => GridPreview(g, r, (GridOptions)o));
            if (t == typeof(ScaleBarOptions)) return Wrap((g, r, o) => ScaleBarPreview(g, r, (ScaleBarOptions)o));
            if (t == typeof(OpenDataOptions)) return Wrap((g, r, o) => OpenDataPreview(g, r, (OpenDataOptions)o));
            if (t == typeof(VegetationOptions)) return Wrap((g, r, o) => VegetationPreview(g, r, (VegetationOptions)o));
            if (t == typeof(VolumeCadOptions)) return Wrap((g, r, o) => VolumePreview(g, r, (VolumeCadOptions)o));
            if (t == typeof(MassCadOptions)) return Wrap((g, r, o) => MassPreview(g, r, o));
            if (t == typeof(GridSurfaceOptions)) return Wrap((g, r, o) => GridSurfacePreview(g, r, (GridSurfaceOptions)o));
            if (t == typeof(SpecialContourOptions)) return Wrap((g, r, o) => SpecialContourPreview(g, r, (SpecialContourOptions)o));
            if (t == typeof(ContourEraseOptions)) return Wrap((g, r, o) => ContourErasePreview(g, r, (ContourEraseOptions)o));
            if (t == typeof(BreakLineOptions) || t == typeof(BreakNearestOptions)) return Wrap((g, r, o) => BreakLinePreview(g, r, (BreakLineOptions)o));
            if (t == typeof(CodeBreakOptions)) return Wrap((g, r, o) => CodeBreakPreview(g, r, (CodeBreakOptions)o));
            if (t == typeof(BreakParallelOptions)) return Wrap((g, r, o) => BreakParallelPreview(g, r, (BreakParallelOptions)o));
            if (t == typeof(BreakTo2DOptions)) return Wrap((g, r, o) => BreakTo2DPreview(g, r, (BreakTo2DOptions)o));
            if (t == typeof(BreakTo3DOptions)) return Wrap((g, r, o) => BreakTo3DPreview(g, r, (BreakTo3DOptions)o));
            if (t == typeof(RotVerifySettings)) return Wrap((g, r, o) => RotVerifyPreview(g, r, (RotVerifySettings)o));
            if (t == typeof(RotExportSettings)) return Wrap((g, r, o) => RotExportPreview(g, r, (RotExportSettings)o));
            if (t == typeof(RotImportSettings)) return Wrap((g, r, o) => RotImportPreview(g, r, (RotImportSettings)o));
            if (t == typeof(TaludSettings)) return Wrap((g, r, o) => TaludPreview(g, r, (TaludSettings)o));
            if (t == typeof(CrossPointsSettings)) return Wrap((g, r, o) => CrossPointsPreview(g, r, (CrossPointsSettings)o));
            if (t == typeof(ProfilePointsSettings)) return Wrap((g, r, o) => ProfilePointsPreview(g, r, (ProfilePointsSettings)o));
            if (t == typeof(AttrTextSettings)) return Wrap((g, r, o) => AttrTextPreview(g, r, (AttrTextSettings)o));
            if (t == typeof(ScaleEditOptions)) return Wrap((g, r, o) => ScaleEditPreview(g, r, (ScaleEditOptions)o));
            if (t == typeof(UncertaintyOptions)) return Wrap((g, r, o) => UncertaintyPreview(g, r, (UncertaintyOptions)o));
            if (t == typeof(PointStyleSettings)) return Wrap((g, r, o) => PointStylePreview(g, r, (PointStyleSettings)o));
            if (t == typeof(Rotate3DOptions)) return Wrap((g, r, o) => Rotate3DPreview(g, r, (Rotate3DOptions)o));
            if (t == typeof(AxisSwapOptions) || t == typeof(AxisSwapFileOptions)) return Wrap((g, r, o) => AxisSwapPreview(g, r, (AxisSwapOptions)o));
            if (t == typeof(TraceConfig)) return Wrap((g, r, o) => TraceConfigPreview(g, r, (TraceConfig)o));
            if (t == typeof(ClassifyOptions)) return Wrap((g, r, o) => ClassifyPreview(g, r, (ClassifyOptions)o));
            if (t == typeof(CodePolyOptions)) return Wrap((g, r, o) => CodePolyPreview(g, r, (CodePolyOptions)o));
            if (t == typeof(RotulateOptions)) return Wrap((g, r, o) => RotulatePreview(g, r, (RotulateOptions)o));
            if (t == typeof(CompareFilesOptions)) return Wrap((g, r, o) => CompareFilesPreview(g, r, (CompareFilesOptions)o));
            if (t == typeof(BoreholeCreateOptions)) return Wrap((g, r, o) => BoreholePreview(g, r, (BoreholeCreateOptions)o));
            if (t == typeof(GeotechSurfaceCadOptions)) return Wrap((g, r, o) => GeotechSurfacePreview(g, r, (GeotechSurfaceCadOptions)o));
            if (t == typeof(SurfaceAsOptions)) return Wrap((g, r, o) => SurfaceAsPreview(g, r, (SurfaceAsOptions)o));
            if (t == typeof(DropOptions)) return Wrap((g, r, o) => DropPreview(g, r, (DropOptions)o));
            if (t == typeof(SegmentStakeCadOptions)) return Wrap((g, r, o) => SegmentStakePreview(g, r, o));
            if (t == typeof(TraStakeCadOptions)) return Wrap((g, r, o) => TraStakePreview(g, r, o));
            if (t == typeof(ListingOptions)) return Wrap((g, r, o) => ListingPreview(g, r, (ListingOptions)o));
            if (t == typeof(CodeOptions)) return Wrap((g, r, o) => CodesPreview(g, r, (CodeOptions)o));
            if (t == typeof(PointSelectionOptions)) return Wrap((g, r, o) => SelectionPreview(g, r, (PointSelectionOptions)o));
            if (t == typeof(ElevationEditOptions)) return Wrap((g, r, o) => ElevationPreview(g, r, (ElevationEditOptions)o));
            if (t == typeof(CodeEditOptions)) return Wrap((g, r, o) => CodeEditPreview(g, r, (CodeEditOptions)o));
            if (t == typeof(LayerEditOptions)) return Wrap((g, r, o) => LayerEditPreview(g, r, (LayerEditOptions)o));
            if (t == typeof(LevelEditOptions)) return Wrap((g, r, o) => LevelEditPreview(g, r, (LevelEditOptions)o));
            if (t == typeof(RenumberEditOptions)) return Wrap((g, r, o) => RenumberPreview(g, r, (RenumberEditOptions)o));
            if (t == typeof(FilterEditOptions)) return Wrap((g, r, o) => FilterPreview(g, r, (FilterEditOptions)o));
            if (t == typeof(RotateEditOptions)) return Wrap((g, r, o) => RotatePreview(g, r, (RotateEditOptions)o));
            if (t == typeof(TranslateEditOptions)) return Wrap((g, r, o) => TranslatePreview(g, r, (TranslateEditOptions)o));
            if (t == typeof(InterpolateEditOptions)) return Wrap((g, r, o) => InterpolatePreview(g, r, (InterpolateEditOptions)o));
            if (t == typeof(GridEditOptions)) return Wrap((g, r, o) => GridPreview(g, r, (GridEditOptions)o));
            if (t == typeof(SlopeEditOptions)) return Wrap((g, r, o) => SlopePreview(g, r, (SlopeEditOptions)o));
            if (t == typeof(GridCreateOptions) || t == typeof(GridSmoothOptions) || t == typeof(GridDespikeOptions) || t == typeof(GridFilterOptions) || t == typeof(GridResampleOptions)
                || t == typeof(GridShiftOptions) || t == typeof(GridMergeOptions) || t == typeof(GridInfoOptions) || t == typeof(GridOutputOptions)) return Wrap((g, r, o) => GridPreview(g, r, o));
            if (t == typeof(MapHeightOptions) || t == typeof(MapSlopeOptions) || t == typeof(MapAspectOptions) || t == typeof(MapArrowOptions) || t == typeof(MapRoughnessOptions)
                || t == typeof(MapViewshedOptions) || t == typeof(MapSightLineOptions) || t == typeof(MapHillshadeOptions)) return Wrap((g, r, o) => TerrainPreview(g, r, o));
            if (t == typeof(CurveGeneralizeOptions) || t == typeof(CurveFilterOptions) || t == typeof(CurveSmoothOptions) || t == typeof(CurveDiscretizeOptions) || t == typeof(CurveJoinSettings)
                || t == typeof(CurveSplitOptions) || t == typeof(CurveClipOptions) || t == typeof(CurveSeparateOptions) || t == typeof(CurveElevationOptions) || t == typeof(CurveElevateOptions)
                || t == typeof(CurveInterpolateOptions)) return Wrap((g, r, o) => CurvePreview(g, r, o));
            if (t == typeof(TransformDefineOptions) || t == typeof(ScaleConvertOptions)) return Wrap((g, r, o) => TransformPreview(g, r, o));
            if (t == typeof(AxisConvertOptions) || t == typeof(AxisInfoOptions) || t == typeof(AxisListOptions) || t == typeof(AxisExportOptions) || t == typeof(AxisImportOptions)) return Wrap((g, r, o) => AxisPreview(g, r, o));
            if (t == typeof(AxisClothoidOptions) || t == typeof(AxisToLineOptions)) return Wrap((g, r, o) => ClothoidPreview(g, r, o));
            if (t == typeof(AlignCalcOptions) || t == typeof(AlignListOptions) || t == typeof(AlignEditOptions) || t == typeof(AlignExportOptions) || t == typeof(AlignImportOptions)) return Wrap((g, r, o) => AlignPreview(g, r, o));
            if (t == typeof(GradeDefineOptions) || t == typeof(GradeEditOptions) || t == typeof(GradeListOptions) || t == typeof(GradeImportOptions) || t == typeof(GradeExportOptions) || t == typeof(GradeTerrainOptions) || t == typeof(GradePlanOptions)) return Wrap((g, r, o) => GradePreview(g, r, o));
            if (t == typeof(CrossAddOptions) || t == typeof(CrossPlanPointsOptions) || t == typeof(CrossCutsOptions)) return Wrap((g, r, o) => CrossToolsPreview(g, r, o));
            if (t == typeof(LonEditOptions) || t == typeof(LonMergeOptions) || t == typeof(LonMergeTraOptions) || t == typeof(LonCompareCadOptions) || t == typeof(LonFromTraOptions)
                || t == typeof(LonPkTraOptions) || t == typeof(LonRegressionCadOptions) || t == typeof(LonFromDrawingOptions)) return Wrap((g, r, o) => LonToolsPreview(g, r, o));
            if (t == typeof(LonIncorporaOptions) || t == typeof(LonProjectPointsOptions) || t == typeof(LonProjectPolylineOptions) || t == typeof(LonPlanPointsOptions)
                || t == typeof(LonToPlanOptions) || t == typeof(LonLabelOptions) || t == typeof(LonBlockOptions) || t == typeof(LonTextOptions)) return Wrap((g, r, o) => LonDrawnPreview(g, r, o));
            if (t == typeof(LonCatenaryOptions)) return Wrap((g, r, o) => CatenaryPreview(g, r, o));
            if (t == typeof(LonSheetsOptions)) return Wrap((g, r, o) => LonSheetsPreview(g, r, o));
            if (t == typeof(LonSectionOptions)) return Wrap((g, r, o) => LonSectionPreview(g, r, o));
            if (t == typeof(GradeAnalyzeOptions) || t == typeof(GradeCompareCadOptions) || t == typeof(GradeToLonOptions) || t == typeof(GradeAdaptOptions) || t == typeof(GradeAutoOptions)) return Wrap((g, r, o) => GradeToolsPreview(g, r, o));
            if (t == typeof(PeralGenOptions) || t == typeof(SobGenOptions) || t == typeof(PeralEditOptions) || t == typeof(PeralInvertOptions) || t == typeof(SobEditOptions)) return Wrap((g, r, o) => SuperPreview(g, r, o));
            if (t == typeof(SegmentDefineOptions) || t == typeof(SegmentReportCadOptions) || t == typeof(SegmentVerifyCadOptions) || t == typeof(SegmentExtractCadOptions) || t == typeof(SegmentToPolylineOptions) || t == typeof(SegmentFromPolylineOptions) || t == typeof(SegmentFromPointsOptions) || t == typeof(SegmentProfilesOptions) || t == typeof(SegmentReviewOptions)) return Wrap((g, r, o) => SegmentPreview(g, r, o));
            if (t == typeof(CrossSkewOptions)) return Wrap((g, r, o) => CrossSkewPreview(g, r, o));
            if (t == typeof(PavementLayersOptions) || t == typeof(PavementMeasureCadOptions) || t == typeof(PavementMedicionesOptions)) return Wrap((g, r, o) => PavementPreview(g, r, o));
            if (t == typeof(WorkUnitAssignOptions) || t == typeof(WorkUnitReportOptions) || t == typeof(WorkUnitConsumptionOptions) || t == typeof(WorkUnitBudgetOptions)) return Wrap((g, r, o) => WorkUnitPreview(g, r, o));
            if (typeof(StakeBasesOptions).IsAssignableFrom(t) || t == typeof(StakePkDespCadOptions) || t == typeof(BaseAxisCadOptions) || t == typeof(BaseFileCadOptions) || t == typeof(BaseCotaCadOptions) || t == typeof(BaseEditCadOptions) || t == typeof(StakeDrawOptions)) return Wrap((g, r, o) => StakePreview(g, r, o));
            if (t == typeof(CompareCadOptions)) return Wrap((g, r, o) => ComparePreview(g, r, o));
            if (t == typeof(EarthworksOptions) || t == typeof(SurfaceClipOptions) || t == typeof(SurfaceMergeOptions)) return Wrap((g, r, o) => EarthworksPreview(g, r, o));
            if (t == typeof(SlopeToSurfaceCadOptions)) return Wrap((g, r, o) => SlopeToSurfacePreview(g, r, (SlopeToSurfaceCadOptions)o));
            if (t == typeof(PondFillCadOptions)) return Wrap((g, r, o) => PondFillPreview(g, r, (PondFillCadOptions)o));
            if (t == typeof(CertificationCadOptions)) return Wrap((g, r, o) => CertificationPreview(g, r, o));
            if (t == typeof(ExecutedCadOptions)) return Wrap((g, r, o) => ExecutedPreview(g, r, o));
            if (typeof(CubicationBaseOptions).IsAssignableFrom(t)) return Wrap((g, r, o) => CubicationPreview(g, r, o));
            if (typeof(AreasBaseOptions).IsAssignableFrom(t)) return Wrap((g, r, o) => AreasPreview(g, r, o));
            if (t == typeof(JunctionCreateOptions) || t == typeof(JunctionGradeOptions) || t == typeof(JunctionTransCadOptions) || t == typeof(JunctionSectionCadOptions) || t == typeof(JunctionDrawCadOptions)) return Wrap((g, r, o) => JunctionPreview(g, r, o));
            if (t == typeof(ProfileEditorSettings) || t == typeof(CrossReviewOptions)) return Wrap((g, r, o) => ProfileEditorPreview(g, r, o is ProfileEditorSettings ? o : AppSettings.Current.RevisorPerfiles));
            if (typeof(CrossBaseOptions).IsAssignableFrom(t) || t == typeof(CrossEditOptions) || t == typeof(CrossListOptions) || t == typeof(CrossJoinOptions) || t == typeof(CrossConcatOptions) || t == typeof(CrossTrimOptions) || t == typeof(CrossCompareOptions) || t == typeof(CrossLonOptions) || t == typeof(CrossInsertOptions)) return Wrap((g, r, o) => CrossPreview(g, r, o));
            if (t == typeof(CrossConvLonOptions) || t == typeof(CrossConvPointsOptions) || t == typeof(CrossConvSectionOptions) || t == typeof(CrossInterpolateCadOptions) || t == typeof(CrossConvPlanOptions) || t == typeof(CrossConvDrawingOptions) || t == typeof(CrossManualOptions)) return Wrap((g, r, o) => CrossConvertPreview(g, r, o));
            if (t == typeof(CrossVolumeCadOptions)) return Wrap((g, r, o) => CrossVolumePreview(g, r, o));
            if (t == typeof(CrossDrawCadOptions) || t == typeof(CrossPlanCadOptions) || t == typeof(CrossProjPolOptions) || t == typeof(CrossProjPunOptions) || t == typeof(CrossAnnotateCadOptions) || t == typeof(CrossFindOptions) || t == typeof(CrossDeleteOptions)) return Wrap((g, r, o) => CrossDrawPreview(g, r, o));
            if (t == typeof(SheetDrawOptions) || t == typeof(SheetNumberOptions) || t == typeof(SheetDeleteOptions) || t == typeof(SheetLayoutOptions) || t == typeof(SheetSaveOptions)) return Wrap((g, r, o) => SheetPreview(g, r, o));
            if (t == typeof(ElevOptions) || t == typeof(LengthOptions) || t == typeof(LayerPickOptions) || t == typeof(SlopeMarkOptions)) return Wrap((g, r, o) => UtilPreview(g, r, o));
            if (typeof(SectionBaseOptions).IsAssignableFrom(t)) return Wrap((g, r, o) => SectionPreview(g, r, o));
            return null;
        }

        /// <summary>Se vuelven a leer los colores de capa al abrir cada diálogo.</summary>
        public static void Reset() => _layerColors = null;

        static Color LayerColor(string layer, Color fallback)
        {
            if (_layerColors == null) _layerColors = CadUtil.LayerColors();
            return layer != null && _layerColors.TryGetValue(layer, out var c) ? Readable(c) : fallback;
        }

        /// <summary>El blanco/negro ACI 7 se ve blanco sobre fondo oscuro; colores muy oscuros se aclaran.</summary>
        static Color Readable(Color c) => c.GetBrightness() < 0.15 ? Color.White : c;

        static void Prepare(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var b = new SolidBrush(Background)) g.FillRectangle(b, r);
        }

        static void Note(Graphics g, Rectangle r, string text)
        {
            using (var f = new Font("Segoe UI", 8f))
            using (var b = new SolidBrush(Color.FromArgb(150, 165, 180)))
                g.DrawString(text, f, b, new RectangleF(r.X + 8, r.Bottom - 34, r.Width - 16, 30));
        }

        static string Fmt(double v, int dec, bool comma) => GeomUtil.Fmt(v, Math.Max(0, Math.Min(6, dec)), comma);

        static float TextPx(double h, float k = 11f) => (float)Math.Max(8, Math.Min(34, h * k));

        // ---------------- Etiquetas de curvas

        static void Labels(Graphics g, Rectangle r, LabelOptions o)
        {
            Prepare(g, r);
            var curveColor = Color.FromArgb(0, 170, 190);
            var textColor = LayerColor(o.Layer, Color.White);
            float px = TextPx(o.TextHeight);
            // 4 curvas; la cota sube hacia abajo para que "hacia cota superior" se distinga de "legible"
            double[] zs = { 120, 125, 130, 135 };
            var curves = new List<PointF[]>();
            for (int i = 0; i < zs.Length; i++)
            {
                var pts = new List<PointF>();
                for (float x = r.Left; x <= r.Right; x += 3)
                    pts.Add(new PointF(x, r.Top + 38 + i * (r.Height - 90) / 3f + 12f * (float)Math.Sin((x - r.Left) / 55.0 + i * 0.8)));
                curves.Add(pts.ToArray());
            }
            // Posiciones a lo largo de la curva (fracción del ancho)
            var positions = new List<float>();
            switch (o.Mode)
            {
                case ModoEtiquetado.Automatico:
                    if (o.AutoPosition == PosicionAutomatica.Extremos) positions.AddRange(new[] { 0.1f, 0.9f });
                    else
                    {
                        int n = (int)Math.Max(1, Math.Min(4, Math.Round(300 / Math.Max(1, o.AutoInterval))));
                        for (int k = 0; k < n; k++) positions.Add((k + 0.5f) / n);
                    }
                    break;
                case ModoEtiquetado.Manual:
                    positions.Add(0.55f);
                    break;
            }
            Pen dir = null;
            PointF d0 = new PointF(r.Left + r.Width * 0.3f, r.Top + 12), d1 = new PointF(r.Left + r.Width * 0.6f, r.Bottom - 40);
            if (o.Mode == ModoEtiquetado.LineasDeDireccion)
            {
                dir = new Pen(Color.FromArgb(220, 220, 90), 1) { DashStyle = DashStyle.Dash };
            }
            for (int i = 0; i < curves.Count; i++)
            {
                var c = curves[i];
                bool labelled = o.OnlyMultiplesOf <= 0 || Math.Abs(Math.IEEERemainder(zs[i], o.OnlyMultiplesOf)) < 1e-6;
                var idx = new List<int>();
                if (labelled)
                {
                    if (o.Mode == ModoEtiquetado.LineasDeDireccion)
                    {
                        float t = (i + 0.5f) / zs.Length;
                        float x = d0.X + (d1.X - d0.X) * t;
                        idx.Add(Nearest(c, x));
                    }
                    else if (o.Mode == ModoEtiquetado.AutomaticoAlineado)
                        foreach (var f in AlignedColumns(o)) idx.Add(Nearest(c, r.Left + r.Width * f));
                    else if (o.Mode == ModoEtiquetado.Manual) { if (i == 1) idx.Add(Nearest(c, r.Left + r.Width * positions[0])); }
                    else foreach (var f in positions) idx.Add(Nearest(c, r.Left + r.Width * f));
                }
                string text = Fmt(zs[i], o.Decimals, o.DecimalComma);
                using (var font = new Font("Arial", px, GraphicsUnit.Pixel))
                {
                    var size = g.MeasureString(text, font);
                    float gap = size.Width / 2 + (float)(o.GapFactor * px);
                    // Curva (partida en las etiquetas si se pide)
                    using (var pen = new Pen(curveColor, 1.4f))
                    {
                        if (o.BreakCurve && idx.Count > 0)
                        {
                            var cuts = idx.Select(k => c[k].X).ToList();
                            var seg = new List<PointF>();
                            foreach (var p in c)
                            {
                                if (cuts.Any(x => Math.Abs(p.X - x) < gap)) { if (seg.Count > 1) g.DrawLines(pen, seg.ToArray()); seg.Clear(); }
                                else seg.Add(p);
                            }
                            if (seg.Count > 1) g.DrawLines(pen, seg.ToArray());
                        }
                        else g.DrawLines(pen, c);
                    }
                    foreach (int k in idx)
                    {
                        var p = c[k];
                        var q = c[Math.Min(c.Length - 1, k + 2)];
                        var a = c[Math.Max(0, k - 2)];
                        float ang = (float)(Math.Atan2(q.Y - a.Y, q.X - a.X) * 180 / Math.PI);
                        if (o.Uphill) ang += 180; // la cota sube hacia abajo
                        var st = g.Save();
                        g.TranslateTransform(p.X, p.Y);
                        g.RotateTransform(ang);
                        var rect = new RectangleF(-size.Width / 2, -size.Height / 2, size.Width, size.Height);
                        if (o.Mask && !o.BreakCurve)
                        {
                            float air = (float)(o.MaskGap * px);
                            using (var bb = new SolidBrush(Background)) g.FillRectangle(bb, rect.X - air, rect.Y + 1 - air, rect.Width + 2 * air, rect.Height - 2 + 2 * air);
                        }
                        using (var tb = new SolidBrush(textColor)) g.DrawString(text, font, tb, rect.Location);
                        g.Restore(st);
                    }
                }
            }
            if (dir != null) { g.DrawLine(dir, d0, d1); dir.Dispose(); }
            if (o.Mode == ModoEtiquetado.AutomaticoAlineado)
                using (var faint = new Pen(Color.FromArgb(110, 220, 220, 90), 1) { DashStyle = DashStyle.Dash })
                    foreach (var f in AlignedColumns(o)) g.DrawLine(faint, r.Left + r.Width * f, r.Top + 8, r.Left + r.Width * f, r.Bottom - 40);
            if (o.Mode == ModoEtiquetado.Manual)
            {
                var p = curves[1][Nearest(curves[1], r.Left + r.Width * 0.55f)];
                using (var pen = new Pen(Color.White, 1))
                {
                    g.DrawLine(pen, p.X - 14, p.Y + 22, p.X + 14, p.Y + 22);
                    g.DrawLine(pen, p.X, p.Y + 8, p.X, p.Y + 36);
                }
            }
            string mode = o.Mode == ModoEtiquetado.Manual ? "Manual: se designa cada etiqueta en pantalla."
                : o.Mode == ModoEtiquetado.AutomaticoAlineado ? (Math.Abs(o.AlignAngle) < 1e-9
                    ? string.Format("Automático alineado: columnas por las líneas de máxima pendiente, del pie a la coronación, cada {0:0} m.", o.AlignSpacing)
                    : string.Format("Automático alineado: columnas sobre rectas a {0:0}° cada {1:0} m.", o.AlignAngle, o.AlignSpacing))
                : o.Mode == ModoEtiquetado.LineasDeDireccion ? "Etiquetas donde una línea de dirección corta las curvas."
                : o.AutoPosition == PosicionAutomatica.Extremos ? "Automático: una etiqueta en cada extremo de la curva."
                : string.Format("Automático: una etiqueta cada {0:0} m de curva.", o.AutoInterval);
            Note(g, r, mode + (o.Uphill ? " Texto orientado hacia la cota superior." : " Texto siempre legible."));
        }

        /// <summary>Columnas del modo alineado en la vista previa (la vista representa unos 300 m).</summary>
        static float[] AlignedColumns(LabelOptions o)
        {
            int n = (int)Math.Max(1, Math.Min(4, Math.Round(300 / Math.Max(1, o.AlignSpacing))));
            return Enumerable.Range(0, n).Select(k => (k + 0.5f) / n).ToArray();
        }

        static int Nearest(PointF[] c, float x)
        {
            int best = 0;
            for (int i = 1; i < c.Length; i++) if (Math.Abs(c[i].X - x) < Math.Abs(c[best].X - x)) best = i;
            return best;
        }

        // ---------------- Cotas situadas

        static void Spots(Graphics g, Rectangle r, SpotOptions o)
        {
            Prepare(g, r);
            // Curvas tenues de fondo para que se vea el efecto de la máscara
            using (var pen = new Pen(Faint, 1))
                for (int i = 0; i < 6; i++)
                {
                    var pts = new List<PointF>();
                    for (float x = r.Left; x <= r.Right; x += 4) pts.Add(new PointF(x, r.Top + 20 + i * (r.Height - 50) / 5f + 8 * (float)Math.Sin((x - r.Left) / 40.0 + i)));
                    g.DrawLines(pen, pts.ToArray());
                }
            var color = LayerColor(o.Layer, Color.White);
            float px = TextPx(o.TextHeight, 13);
            float k = px / (float)Math.Max(0.01, o.TextHeight); // píxeles por metro
            var spots = new[] { new PointF(0.25f, 0.3f), new PointF(0.62f, 0.52f), new PointF(0.3f, 0.75f) };
            double[] z = { 512.437, 509.8, 507.25 };
            using (var font = new Font("Arial", px, GraphicsUnit.Pixel))
            using (var pen = new Pen(color, 1.3f))
            using (var brush = new SolidBrush(color))
            using (var bg = new SolidBrush(Background))
            {
                for (int i = 0; i < spots.Length; i++)
                {
                    var p = new PointF(r.Left + r.Width * spots[i].X, r.Top + (r.Height - 40) * spots[i].Y);
                    float s = (float)Math.Max(2, o.MarkerSize * k / 2);
                    switch (o.Marker)
                    {
                        case Marcador.Cruz: g.DrawLine(pen, p.X - s, p.Y, p.X + s, p.Y); g.DrawLine(pen, p.X, p.Y - s, p.X, p.Y + s); break;
                        case Marcador.Punto: g.FillEllipse(brush, p.X - 2, p.Y - 2, 4, 4); break;
                        case Marcador.Circulo: g.DrawEllipse(pen, p.X - s, p.Y - s, 2 * s, 2 * s); break;
                    }
                    string text = Fmt(z[i], o.Decimals, o.DecimalComma);
                    var size = g.MeasureString(text, font);
                    var st = g.Save();
                    g.TranslateTransform(p.X, p.Y);
                    g.RotateTransform(-(float)o.Angle);
                    // Punto de inserción abajo a la izquierda, desplazado (x altura)
                    float tx = (float)(o.OffsetX * px), ty = -(float)(o.OffsetY * px) - size.Height * 0.85f;
                    float air = (float)(o.MaskGap * px);
                    if (o.Mask) g.FillRectangle(bg, tx - air, ty + 2 - air, size.Width + 2 * air, size.Height - 3 + 2 * air);
                    g.DrawString(text, font, brush, tx, ty);
                    g.Restore(st);
                }
            }
            Note(g, r, o.Marker == Marcador.Ninguno ? "Sin marcador: sólo el texto de la cota." : "El marcador y el texto se borran juntos con «Borrar etiquetas».");
        }

        // ---------------- Pistas y viales

        static TrackSettings _lastTrack;
        static TrackEdges _lastEdges;

        static void Track(Graphics g, Rectangle r, TrackSettings o)
        {
            Prepare(g, r);
            TrackEdges e;
            try { e = TrackSample(o); }
            catch (Exception ex) { Note(g, r, "Sin vista previa: " + ex.Message); return; }

            // Encaje en el recuadro
            var all = e.Left.Concat(e.Right).Concat(e.Axis).ToList();
            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            var area = new RectangleF(r.Left + 14, r.Top + 30, r.Width - 28, r.Height - 76);
            float s = (float)Math.Min(area.Width / (maxX - minX), area.Height / (maxY - minY));
            float ox = area.Left + (area.Width - (float)(maxX - minX) * s) / 2, oy = area.Top + (area.Height + (float)(maxY - minY) * s) / 2;
            PointF P(XYZ p) => new PointF(ox + (float)(p.X - minX) * s, oy - (float)(p.Y - minY) * s);

            // Plataforma rellena
            var poly = e.Left.Select(P).Concat(Enumerable.Reverse(e.Right).Select(P)).ToArray();
            using (var b = new SolidBrush(Color.FromArgb(60, 120, 110, 95))) g.FillPolygon(b, poly);

            var color = Readable(CadUtil.AciColor(o.ColorEdges));
            using (var pen = new Pen(color, 1.8f))
            using (var vb = new SolidBrush(color))
                foreach (var side in new[] { e.Left, e.Right })
                {
                    // Borde que no se dibuja: sólo se insinúa
                    bool drawn = o.Sides == BordesVial.Ambos || o.Sides == BordesVial.MasCercano
                        || (o.Sides == BordesVial.Izquierdo) == (side == e.Left);
                    if (!drawn)
                    {
                        using (var faint = new Pen(Color.FromArgb(90, color), 1f) { DashStyle = DashStyle.Dot })
                            g.DrawLines(faint, side.Select(P).ToArray());
                        continue;
                    }
                    if (o.Finish == AcabadoVial.Arcos)
                    {
                        var segs = PolylineTools.FitTangentArcs(side, Math.Max(0.01, o.Simplify));
                        var pts = new List<PointF>();
                        foreach (var sg in segs) pts.AddRange(PolylineTools.Sample(sg, 0.5).Select(P));
                        if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
                        foreach (var sg in segs) { var v = P(sg.Start); g.FillEllipse(vb, v.X - 2, v.Y - 2, 4, 4); }
                    }
                    else
                    {
                        var simple = RasterOps.Simplify(side, Math.Max(0.01, o.Simplify)).Select(P).ToArray();
                        if (simple.Length > 1) g.DrawLines(pen, simple);
                        foreach (var v in simple) g.FillRectangle(vb, v.X - 1.5f, v.Y - 1.5f, 3, 3);
                    }
                }
            if (o.DrawAxis)
                using (var pen = new Pen(Color.FromArgb(230, 80, 80), 1.2f) { DashStyle = DashStyle.DashDot })
                    g.DrawLines(pen, e.Axis.Select(P).ToArray());

            using (var f = new Font("Segoe UI", 8.5f))
            using (var b = new SolidBrush(Color.FromArgb(200, 210, 220)))
                g.DrawString(string.Format("Herradura de radio 10 m · ancho {0:0.0} m", o.DefaultWidth), f, b, r.Left + 8, r.Top + 7);
            string finish = o.Finish == AcabadoVial.Arcos ? "Bordes sólo con arcos tangentes (puntos: inicio de cada arco)."
                : o.Finish == AcabadoVial.Polilinea3D ? "Polilínea 3D: un vértice por punto medido." : "Polilínea 2D de rectas.";
            Note(g, r, (o.CurveWidening ? "Con sobreancho en el interior de la curva. " : "Sin sobreancho. ") + finish);
        }

        static TrackEdges TrackSample(TrackSettings o)
        {
            // Sólo se recalcula si cambian las opciones que afectan a la geometría
            if (_lastTrack != null && _lastEdges != null && _lastTrack.DefaultWidth == o.DefaultWidth && _lastTrack.CurveWidening == o.CurveWidening
                && _lastTrack.VehicleLength == o.VehicleLength && _lastTrack.TightRadius == o.TightRadius && _lastTrack.WidthSmoothing == o.WidthSmoothing
                && _lastTrack.Step == o.Step && _lastTrack.MaxWidth == o.MaxWidth)
                return _lastEdges;
            const double size = 160;
            int n = (int)(size / 0.5);
            var d = new float[n * n];
            for (int k = 0; k < d.Length; k++) d[k] = 500f;
            var dem = new GridDem(n, n, -size / 2, size / 2, 0.5, 0.5, d);
            var axis = new List<XYZ>();
            for (double x = -30; x <= 15; x += 1) axis.Add(new XYZ(x, -10, 0));
            for (double a = -90; a <= 90; a += 5) axis.Add(new XYZ(15 + 10 * Math.Cos(a * Math.PI / 180), 10 * Math.Sin(a * Math.PI / 180), 0));
            for (double x = 15; x >= -30; x -= 1) axis.Add(new XYZ(x, 10, 0));
            var opt = o.ToCore();
            opt.ColorDistance = 0;
            var e = new TrackAnalyzer(dem, opt).Edges(axis, false);
            _lastTrack = AppSettings.Clone(o);
            _lastEdges = e;
            return e;
        }

        // ---------------- Puntos

        static void Points(Graphics g, Rectangle r, PointDrawOptions o)
        {
            Prepare(g, r);
            var color = LayerColor(o.Layer, Color.FromArgb(255, 220, 80));
            float px = TextPx(o.TextHeight, 26);
            var pts = new[] { new PointF(0.18f, 0.25f), new PointF(0.52f, 0.5f), new PointF(0.2f, 0.72f) };
            string[] names = { "101", "102", "103" }, codes = { "ARQ", "TN", "BORDE" };
            double[] z = { 512.437, 509.8, 507.251 };
            using (var font = new Font("Arial", px, GraphicsUnit.Pixel))
            using (var pen = new Pen(color, 1.2f))
            using (var b = new SolidBrush(color))
            {
                for (int i = 0; i < pts.Length; i++)
                {
                    var p = new PointF(r.Left + r.Width * pts[i].X, r.Top + (r.Height - 40) * pts[i].Y);
                    float s = 0.3f * px;
                    g.DrawLine(pen, p.X - s, p.Y - s, p.X + s, p.Y + s);
                    g.DrawLine(pen, p.X - s, p.Y + s, p.X + s, p.Y - s);
                    // Atributos como en el bloque ITCP_PUNTO: x=0,5 · y = 0,4 / -0,9 / -2,2 (x altura)
                    void Att(string text, double y, bool show)
                    {
                        if (!show || string.IsNullOrEmpty(text)) return;
                        g.DrawString(text, font, b, p.X + 0.5f * px - 2, p.Y - (float)y * px - px * 1.1f);
                    }
                    Att((o.NamePrefix ?? "") + names[i], 0.4, o.ShowName);
                    Att(Fmt(z[i], o.DecimalsZ, false), -0.9, o.ShowZ);
                    Att(codes[i], -2.2, o.ShowCode);
                }
            }
            var shown = new List<string>();
            if (o.ShowName) shown.Add("nombre");
            if (o.ShowZ) shown.Add("cota");
            if (o.ShowCode) shown.Add("código");
            Note(g, r, shown.Count == 0 ? "Sólo el símbolo: los atributos quedan ocultos (se pueden mostrar con Visibilidad)."
                : "Se muestran: " + string.Join(", ", shown) + (o.Draw3D ? ". Puntos a su cota (3D)." : ". Puntos en Z = 0."));
        }

        // ---------------- Curvado

        static void Contours(Graphics g, Rectangle r, ContourOptions o)
        {
            Prepare(g, r);
            var cn = Readable(CadUtil.AciColor(o.ColorNormal));
            var cm = Readable(CadUtil.AciColor(o.ColorMaster));
            double eq = Math.Max(0.01, o.Interval), master = Math.Max(eq, o.MasterInterval);
            int count = 12;
            double z0 = Math.Ceiling(500 / master) * master;
            using (var font = new Font("Segoe UI", 8f))
            {
                for (int i = 0; i < count; i++)
                {
                    double z = z0 + i * eq;
                    bool isMaster = Math.Abs(Math.IEEERemainder(z, master)) < eq * 1e-3;
                    var pts = new List<PointF>();
                    float y = r.Bottom - 50 - i * (r.Height - 80) / (float)(count - 1);
                    for (float x = r.Left; x <= r.Right; x += 3)
                        pts.Add(new PointF(x, y + 14f * (float)Math.Sin((x - r.Left) / 60.0) + 6f * (float)Math.Sin((x - r.Left) / 23.0 + i * 0.3)));
                    using (var pen = new Pen(isMaster ? cm : cn, isMaster ? 2f : 1f)) g.DrawLines(pen, pts.ToArray());
                    if (isMaster)
                        using (var b = new SolidBrush(cm)) g.DrawString(Fmt(z, eq < 1 ? 1 : 0, false), font, b, r.Right - 40, pts[pts.Count - 1].Y - 16);
                }
            }
            Note(g, r, string.Format("Normales cada {0} m en {1}; directoras cada {2} m en {3}.",
                Fmt(eq, eq < 1 ? 2 : 0, true), o.LayerNormal, Fmt(master, master < 1 ? 2 : 0, true), o.LayerMaster));
        }
    }
}
