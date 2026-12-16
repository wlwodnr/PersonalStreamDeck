static class Program {
    [STAThread]
    public static int Main(string[] args){
        ApplicationConfiguration.Initialize();
        using var mutex=new System.Threading.Mutex(true,"Local\\MercuryDeckPSD",out var first);
        if(!first){MessageBox.Show("이미 실행 중입니다. 작업 표시줄에서 Mercury Deck을 열어 주세요.");return 0;}
        try{
            var deck=File.Exists(Deck.FileName)?Deck.Decode(File.ReadAllText(Deck.FileName)):new Deck();
            using var editor=new Editor(deck);
            Application.Run(editor);
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,"Mercury Deck");return 1;}
    }
}
