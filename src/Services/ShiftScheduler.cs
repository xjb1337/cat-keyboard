using System;
using CatKeyboard.Models;

namespace CatKeyboard.Services
{
    public static class ShiftScheduler
    {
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

            int curMin = now.Hour * 60 + now.Minute;
            int dayMin = settings.DayStartHour * 60 + settings.DayStartMinute;
            int nightMin = settings.NightStartHour * 60 + settings.NightStartMinute;

            if (dayMin == nightMin)
            {
                return CatVariant.White;
            }

            bool isDay;
            if (dayMin < nightMin)
            {
                isDay = (curMin >= dayMin && curMin < nightMin);
            }
            else
            {
                // Wrapped overnight daytime window
                isDay = (curMin >= dayMin || curMin < nightMin);
            }

            return isDay ? CatVariant.White : CatVariant.Black;
        }
    }
}
