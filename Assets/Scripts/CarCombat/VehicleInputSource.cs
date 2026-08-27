using PocketController;
using UnityEngine.InputSystem;

namespace CarCombat
{
    public enum InputSourceType { Phone, Keyboard, Gamepad }

    /// What drives one VehicleController: a phone, a specific Gamepad
    /// instance (not Gamepad.current - each local player needs their own), or
    /// the shared keyboard.
    public readonly struct VehicleInputSource
    {
        public readonly InputSourceType Type;
        public readonly PocketPlayerSensors Phone;
        public readonly Gamepad Gamepad;

        VehicleInputSource(InputSourceType type, PocketPlayerSensors phone, Gamepad gamepad)
        {
            Type = type;
            Phone = phone;
            Gamepad = gamepad;
        }

        public static VehicleInputSource FromPhone(PocketPlayerSensors phone) => new(InputSourceType.Phone, phone, null);
        public static VehicleInputSource FromGamepad(Gamepad gamepad) => new(InputSourceType.Gamepad, null, gamepad);
        public static readonly VehicleInputSource Keyboard = new(InputSourceType.Keyboard, null, null);
    }
}
