using System;
using System.Drawing;
using CatKeyboard.Models;

namespace CatKeyboard.Services
{
    public static class EdgeDockHelper
    {
        public const double OverdragThresholdDip = 22.0;
        public const double PopOutMarginDip = 14.0;
        public const int BezelCursorMarginPx = 4;

        public static bool HasAdjacentScreen(
            Rectangle currentBounds,
            Rectangle[] allScreenBounds,
            EdgeDockSide side,
            double windowCenterYDev)
        {
            if (allScreenBounds == null || side == EdgeDockSide.None) return false;
            for (int i = 0; i < allScreenBounds.Length; i++)
            {
                Rectangle other = allScreenBounds[i];
                if (other == currentBounds) continue;

                bool verticalMatch = windowCenterYDev >= other.Top - 24.0 &&
                                     windowCenterYDev <= other.Bottom + 24.0;
                if (!verticalMatch) continue;

                if (side == EdgeDockSide.Left && Math.Abs(other.Right - currentBounds.Left) <= 4)
                {
                    return true;
                }
                if (side == EdgeDockSide.Right && Math.Abs(other.Left - currentBounds.Right) <= 4)
                {
                    return true;
                }
            }
            return false;
        }

        public static EdgeDockSide DetectEdgeDockTrigger(
            double winLeftDip,
            double winWidthDip,
            double workAreaLeftDip,
            double workAreaRightDip,
            int cursorXDev,
            Rectangle screenBoundsDev,
            Rectangle[] allScreenBoundsDev,
            double windowCenterYDev)
        {
            bool leftHit = (winLeftDip <= workAreaLeftDip - OverdragThresholdDip) ||
                           (cursorXDev <= screenBoundsDev.Left + BezelCursorMarginPx);
            if (leftHit && !HasAdjacentScreen(screenBoundsDev, allScreenBoundsDev, EdgeDockSide.Left, windowCenterYDev))
            {
                return EdgeDockSide.Left;
            }

            bool rightHit = (winLeftDip + winWidthDip >= workAreaRightDip + OverdragThresholdDip) ||
                            (cursorXDev >= screenBoundsDev.Right - 1 - BezelCursorMarginPx);
            if (rightHit && !HasAdjacentScreen(screenBoundsDev, allScreenBoundsDev, EdgeDockSide.Right, windowCenterYDev))
            {
                return EdgeDockSide.Right;
            }

            return EdgeDockSide.None;
        }

        public static double ComputePopOutLeft(
            EdgeDockSide side,
            double workAreaLeftDip,
            double workAreaRightDip,
            double expandedWidthDip)
        {
            double maxLeft = workAreaRightDip - expandedWidthDip;
            if (maxLeft < workAreaLeftDip) maxLeft = workAreaLeftDip;

            double targetLeft;
            if (side == EdgeDockSide.Left)
            {
                targetLeft = workAreaLeftDip + PopOutMarginDip;
            }
            else if (side == EdgeDockSide.Right)
            {
                targetLeft = workAreaRightDip - expandedWidthDip - PopOutMarginDip;
            }
            else
            {
                targetLeft = workAreaRightDip - expandedWidthDip - PopOutMarginDip;
            }

            if (targetLeft < workAreaLeftDip) targetLeft = workAreaLeftDip;
            if (targetLeft > maxLeft) targetLeft = maxLeft;
            return targetLeft;
        }
    }
}
