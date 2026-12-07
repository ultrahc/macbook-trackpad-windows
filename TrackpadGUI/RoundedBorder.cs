using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TrackpadGUI;

/// <summary>
/// 会把子元素裁成真圆角的 Border。
///
/// ⚠️ 实测踩坑：WPF 的 Border 只会把【自己的 Background】画成圆角，
///    Child 是【不裁剪】的 —— 之前把模糊背景图和磨砂层直接塞进 Border.Child，
///    结果窗口四角是方的（用户反馈「圆角矩形没做好」）。
///    这里在 ArrangeOverride 里按 CornerRadius 生成 RectangleGeometry 当 Clip。
/// </summary>
public class RoundedBorder : Border
{
    protected override Size ArrangeOverride(Size finalSize)
    {
        double maxR = Math.Min(finalSize.Width, finalSize.Height) / 2;
        if (maxR > 0)
        {
            double r = Math.Max(0, Math.Min(CornerRadius.TopLeft, maxR));
            Clip = new RectangleGeometry(new Rect(0, 0, finalSize.Width, finalSize.Height), r, r);
        }
        return base.ArrangeOverride(finalSize);
    }
}
