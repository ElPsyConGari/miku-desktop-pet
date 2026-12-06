using System;
class TapTests {
    static void Check(bool value,string name){if(!value)throw new Exception(name);Console.WriteLine("PASS "+name);}
    static void Main(){
        var g=new TapGesture();
        g.Begin(4,10,2,7);Check(g.Step(5,11,2.08f,false,true)==TapGesture.Result.Tap,"brief stationary release is one tap");
        Check(g.Step(5,11,2.10f,false,true)==TapGesture.Result.None,"no repeated release");
        g.Begin(4,10,2,7);Check(g.Step(16,12,2.04f,true,false)==TapGesture.Result.Drag,"displacement starts drag during press");
        Check(g.Step(4,10,2.12f,false,true)==TapGesture.Result.None,"dragging back to the starting point is not a click");
        g.Begin(0,0,0,6);Check(g.Step(0,0,.41f,true,false)==TapGesture.Result.Drag,"hold starts native pickup");
        g.Begin(0,0,0,6);g.Cancel();Check(g.Step(0,0,.11f,false,true)==TapGesture.Result.None,"menu/cancel discards press");
        g.Begin(0,0,0,6);Check(g.Step(0,0,1,false,true)==TapGesture.Result.None,"long release between frames does not tap");
    }
}
