using Android.Hardware;
using RCsetup.Logic;
using System.Numerics;

namespace RCsetup;

// Uses the Android fused game vector when present; otherwise fuses raw sensors.
internal sealed class OrientationSource : Java.Lang.Object, ISensorEventListener
{
    readonly SensorManager? manager = Android.App.Application.Context
        .GetSystemService(Android.Content.Context.SensorService) as SensorManager;
    readonly Action<Quaternion> sample;
    OrientationFusion fusion = new();
    bool raw;
    public bool Interrupted => raw && fusion.Interrupted;
    public bool UsingRaw => raw;
    public OrientationSource(Action<Quaternion> sample) => this.sample = sample;

    public bool Start()
    {
        Stop(); fusion = new(); raw = false;
        if (manager == null) return false;
        var game = manager.GetDefaultSensor(SensorType.GameRotationVector);
        if (game != null && manager.RegisterListener(this, game, SensorDelay.Game)) return true;
        manager.UnregisterListener(this);
        var accel = manager.GetDefaultSensor(SensorType.Accelerometer);
        var gyro = manager.GetDefaultSensor(SensorType.Gyroscope);
        if (accel == null || gyro == null) return false;
        raw = true;
        if (manager.RegisterListener(this, accel, SensorDelay.Game) &&
            manager.RegisterListener(this, gyro, SensorDelay.Game)) return true;
        Stop(); return false;
    }

    public void Stop() => manager?.UnregisterListener(this);
    public void OnAccuracyChanged(Sensor? sensor, SensorStatus accuracy) { }
    public void OnSensorChanged(SensorEvent? e)
    {
        var v = e?.Values;
        if (e?.Sensor == null || v == null) return;
        if (!raw)
        {
            if (e.Sensor.Type != SensorType.GameRotationVector || v.Count < 4) return;
            var q = new Quaternion(v[0], v[1], v[2], v[3]);
            var norm = q.LengthSquared();
            if (float.IsFinite(norm) && norm > .9f && norm < 1.1f) sample(Quaternion.Normalize(q));
            return;
        }
        if (v.Count < 3) return;
        var vec = new Vector3(v[0], v[1], v[2]);
        double time = e.Timestamp * 1e-9;
        if (e.Sensor.Type == SensorType.Accelerometer) fusion.Acceleration(vec, time);
        else if (e.Sensor.Type == SensorType.Gyroscope) fusion.AngularVelocity(vec, time);
        if (e.Sensor.Type == SensorType.Gyroscope && fusion.Orientation is Quaternion orientation) sample(orientation);
    }
}
