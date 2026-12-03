#include <Wire.h>
#include <LiquidCrystal_I2C.h>

LiquidCrystal_I2C lcd(0x27, 16, 2);

void setup()
{
    Serial.begin(115200);

    Wire.begin(21, 22);
    Wire.setClock(100000);

    delay(500);

    lcd.init();
    lcd.backlight();
    lcd.clear();

    lcd.setCursor(0, 0);
    lcd.print("PILOT REFLEX");

    lcd.setCursor(0, 1);
    lcd.print("LCD TEST OK");
}

void loop()
{
}