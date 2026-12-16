
// The test scene has a fixed origin and no game assembly.
using UnityEngine;

 static class Datum {public static Transform origin=>null;}
 static class Plugin {public static void Log(string text)=>Debug.Log(text);}
 public static class LandingGear {
  public enum GearState {Uninitialized,LockedRetracted,LockedExtended,Retracting,Extending}
 }




