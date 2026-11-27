using System;
using CatKeyboard.Models;

namespace CatKeyboard.Services
{
    public static class ShiftScheduler
    {
        public static bool IsDayWindow(AppSettings settings, DateTime now)
        {
            int curMin = now.Hour * 60 + now.Minute;
            int dayMin = settings.DayStartHour * 60 + settings.DayStartMinute;
            int nightMin = settings.NightStartHour * 60 + settings.NightStartMinute;

            if (dayMin == nightMin)
            {
                return true;
            }

            if (dayMin < nightMin)
            {
                return (curMin >= dayMin && curMin < nightMin);
            }
            return (curMin >= dayMin || curMin < nightMin);
        }

        public static CatVariant ResolveVariant(AppSettings settings, DateTime now)
        {
            if (settings.ShiftMode == ShiftMode.ForceWhite)
            {
                return CatVariant.White;
            }
            if (settings.ShiftMode == ShiftMode.ForceBlack)
            {
                return CatVariant.Black;
            }
            if (settings.ShiftMode == ShiftMode.Fixed)
            {
                return settings.FixedCatVariant;
            }

            return IsDayWindow(settings, now) ? settings.DayCatVariant : settings.NightCatVariant;
        }
    }
}
