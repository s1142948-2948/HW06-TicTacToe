using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TicTacToe;

public class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        DoubleBuffered = true;
    }
}

public class MainForm : Form
{
    private const string StudentId = "1142948";

    private const char Human = 'O';
    private const char Ai = 'X';

    private static readonly int[][] Lines =
    {
        new[] {0,1,2}, new[] {3,4,5}, new[] {6,7,8},
        new[] {0,3,6}, new[] {1,4,7}, new[] {2,5,8},
        new[] {0,4,8}, new[] {2,4,6}
    };

    private static readonly Color BgColor = Color.FromArgb(16, 36, 58);
    private static readonly Color GridColor = Color.FromArgb(47, 90, 130);
    private static readonly Color HoverColor = Color.FromArgb(24, 53, 82);
    private static readonly Color XColor = Color.FromArgb(255, 183, 3);
    private static readonly Color OColor = Color.FromArgb(142, 202, 230);
    private static readonly Color WinColor = Color.FromArgb(251, 133, 0);
    private static readonly Color[] ConfettiColors =
    {
        Color.FromArgb(255, 183, 3), Color.FromArgb(142, 202, 230), Color.FromArgb(251, 133, 0),
        Color.White, Color.FromArgb(144, 238, 144), Color.FromArgb(255, 105, 180)
    };

    private class Particle
    {
        public float X, Y, Vx, Vy, Life, Decay, Size;
        public bool Gravity;
        public Color Color;
    }

    private class Ripple
    {
        public PointF Center;
        public float T;
        public Color Color;
    }

    private readonly char[] board = new char[9];
    private readonly float[] progress = new float[9];
    private readonly List<Particle> particles = new List<Particle>();
    private readonly List<Ripple> ripples = new List<Ripple>();
    private readonly Random rnd = new Random();
    private int[] winLine;
    private float lineProgress;
    private float shake;
    private int blink;
    private bool over, aiThinking;
    private int hover = -1;
    private int scoreHuman, scoreDraw, scoreAi;

    private readonly BufferedPanel panel = new BufferedPanel();
    private readonly Label titleLabel = new Label();
    private readonly Label statusLabel = new Label();
    private readonly Label scoreLabel = new Label();
    private readonly Button restartButton = new Button();
    private readonly Button musicButton = new Button();
    private readonly Timer animTimer = new Timer { Interval = 16 };
    private readonly Timer aiTimer = new Timer { Interval = 650 };

    public MainForm()
    {
        Text = StudentId + " HW06 井字棋";
        ClientSize = new Size(400, 560);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgColor;
        ForeColor = Color.White;
        Font = new Font("Microsoft JhengHei UI", 12f);

        titleLabel.Text = StudentId + " HW06 井字棋";
        titleLabel.Font = new Font("Microsoft JhengHei UI", 18f, FontStyle.Bold);
        titleLabel.SetBounds(0, 14, 400, 40);
        titleLabel.TextAlign = ContentAlignment.MiddleCenter;

        statusLabel.Font = new Font("Microsoft JhengHei UI", 16f, FontStyle.Bold);
        statusLabel.SetBounds(0, 58, 400, 34);
        statusLabel.TextAlign = ContentAlignment.MiddleCenter;

        panel.SetBounds(20, 100, 360, 360);
        panel.BackColor = BgColor;
        panel.Paint += DrawBoard;
        panel.MouseClick += PanelClick;
        panel.MouseMove += PanelMove;
        panel.MouseLeave += (s, e) => { hover = -1; panel.Invalidate(); };

        scoreLabel.SetBounds(0, 472, 400, 30);
        scoreLabel.TextAlign = ContentAlignment.MiddleCenter;

        StyleButton(restartButton, "重新開始", XColor, 50, 510, 150);
        restartButton.Click += (s, e) =>
        {
            Sound.Play("click");
            ResetGame();
        };

        StyleButton(musicButton, "音樂：開", OColor, 215, 510, 135);
        musicButton.Click += (s, e) =>
        {
            Sound.SetEnabled(!Sound.Enabled);
            musicButton.Text = Sound.Enabled ? "音樂：開" : "音樂：關";
        };

        Controls.AddRange(new Control[] { titleLabel, statusLabel, panel, scoreLabel, restartButton, musicButton });

        animTimer.Tick += AnimTick;
        animTimer.Start();
        aiTimer.Tick += AiTick;

        Sound.Init();
        Sound.StartMusic();
        FormClosed += (s, e) => Sound.Shutdown();

        ResetGame();
    }

    private static void StyleButton(Button b, string text, Color back, int x, int y, int w)
    {
        b.Text = text;
        b.SetBounds(x, y, w, 38);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.BackColor = back;
        b.ForeColor = BgColor;
        b.Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
        b.TabStop = false;
    }

    private void ResetGame()
    {
        aiTimer.Stop();
        Array.Clear(board, 0, 9);
        Array.Clear(progress, 0, 9);
        particles.Clear();
        ripples.Clear();
        winLine = null;
        lineProgress = 0;
        shake = 0;
        blink = 0;
        over = false;
        aiThinking = false;
        statusLabel.Text = "";
        statusLabel.ForeColor = Color.White;
        UpdateScore();
        panel.Invalidate();
    }

    private void UpdateScore()
    {
        scoreLabel.Text = $"你 {scoreHuman}　平手 {scoreDraw}　電腦 {scoreAi}";
    }

    private float CellSize => panel.Width / 3f;

    private int CellAt(Point p)
    {
        float c = CellSize;
        int col = (int)(p.X / c), row = (int)(p.Y / c);
        if (col < 0 || col > 2 || row < 0 || row > 2) return -1;
        return row * 3 + col;
    }

    private void PanelMove(object sender, MouseEventArgs e)
    {
        int h = CellAt(e.Location);
        if (h != hover) { hover = h; panel.Invalidate(); }
    }

    private void PanelClick(object sender, MouseEventArgs e)
    {
        int i = CellAt(e.Location);
        if (i < 0 || over || aiThinking || board[i] != '\0') return;

        PlacePiece(i, Human);
        if (CheckEnd()) return;

        aiThinking = true;
        aiTimer.Start();
    }

    private void AiTick(object sender, EventArgs e)
    {
        aiTimer.Stop();
        PlacePiece(BestMove(), Ai);
        aiThinking = false;
        CheckEnd();
    }

    private void PlacePiece(int i, char mark)
    {
        board[i] = mark;
        progress[i] = 0;
        Sound.Play(mark == 'X' ? "x" : "o");
        SpawnPlaceEffect(i, mark);
    }

    private PointF CellCenter(int i) =>
        new PointF((i % 3) * CellSize + CellSize / 2f, (i / 3) * CellSize + CellSize / 2f);

    private void SpawnPlaceEffect(int i, char mark)
    {
        PointF c = CellCenter(i);
        Color col = mark == 'X' ? XColor : OColor;
        ripples.Add(new Ripple { Center = c, T = 0, Color = col });
        for (int k = 0; k < 16; k++)
        {
            double angle = rnd.NextDouble() * Math.PI * 2;
            float speed = 2f + (float)rnd.NextDouble() * 4f;
            particles.Add(new Particle
            {
                X = c.X,
                Y = c.Y,
                Vx = (float)Math.Cos(angle) * speed,
                Vy = (float)Math.Sin(angle) * speed,
                Life = 1f,
                Decay = 0.03f + (float)rnd.NextDouble() * 0.02f,
                Size = 3f + (float)rnd.NextDouble() * 4f,
                Color = col,
                Gravity = false
            });
        }
    }

    private void SpawnConfetti(int[] line)
    {
        for (int k = 0; k < 70; k++)
        {
            PointF c = CellCenter(line[rnd.Next(3)]);
            particles.Add(new Particle
            {
                X = c.X,
                Y = c.Y,
                Vx = ((float)rnd.NextDouble() - 0.5f) * 7f,
                Vy = -(2f + (float)rnd.NextDouble() * 7f),
                Life = 1f,
                Decay = 0.012f + (float)rnd.NextDouble() * 0.01f,
                Size = 4f + (float)rnd.NextDouble() * 5f,
                Color = ConfettiColors[rnd.Next(ConfettiColors.Length)],
                Gravity = true
            });
        }
    }

    private static int[] GetWinner(char[] b)
    {
        foreach (var l in Lines)
            if (b[l[0]] != '\0' && b[l[0]] == b[l[1]] && b[l[0]] == b[l[2]]) return l;
        return null;
    }

    private static bool Full(char[] b)
    {
        foreach (char c in b) if (c == '\0') return false;
        return true;
    }

    private bool CheckEnd()
    {
        int[] w = GetWinner(board);
        if (w != null)
        {
            over = true;
            winLine = w;
            if (board[w[0]] == Human)
            {
                scoreHuman++;
                statusLabel.Text = "勝利";
                statusLabel.ForeColor = Color.FromArgb(144, 238, 144);
                Sound.Play("win");
                SpawnConfetti(w);
            }
            else
            {
                scoreAi++;
                statusLabel.Text = "失敗";
                statusLabel.ForeColor = Color.FromArgb(255, 107, 107);
                Sound.Play("lose");
                shake = 14f;
            }
        }
        else if (Full(board))
        {
            over = true;
            scoreDraw++;
            statusLabel.Text = "平手";
            statusLabel.ForeColor = Color.White;
            Sound.Play("draw");
        }
        else return false;
        UpdateScore();
        return true;
    }

    private int BestMove()
    {
        int best = int.MinValue, move = -1;
        for (int i = 0; i < 9; i++)
        {
            if (board[i] != '\0') continue;
            board[i] = Ai;
            int s = Minimax(false, 1, int.MinValue, int.MaxValue);
            board[i] = '\0';
            if (s > best) { best = s; move = i; }
        }
        return move;
    }

    private int Minimax(bool isAi, int depth, int alpha, int beta)
    {
        int[] w = GetWinner(board);
        if (w != null) return board[w[0]] == Ai ? 10 - depth : depth - 10;
        if (Full(board)) return 0;

        int best = isAi ? int.MinValue : int.MaxValue;
        for (int i = 0; i < 9; i++)
        {
            if (board[i] != '\0') continue;
            board[i] = isAi ? Ai : Human;
            int s = Minimax(!isAi, depth + 1, alpha, beta);
            board[i] = '\0';
            if (isAi) { best = Math.Max(best, s); alpha = Math.Max(alpha, s); }
            else { best = Math.Min(best, s); beta = Math.Min(beta, s); }
            if (beta <= alpha) break;
        }
        return best;
    }

    private void AnimTick(object sender, EventArgs e)
    {
        for (int i = 0; i < 9; i++)
            if (board[i] != '\0' && progress[i] < 1f) progress[i] = Math.Min(1f, progress[i] + 0.07f);

        if (winLine != null)
        {
            blink++;
            bool done = progress[winLine[0]] >= 1f && progress[winLine[1]] >= 1f && progress[winLine[2]] >= 1f;
            if (done && lineProgress < 1f) lineProgress = Math.Min(1f, lineProgress + 0.05f);
        }

        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.X += p.Vx;
            p.Y += p.Vy;
            if (p.Gravity) p.Vy += 0.18f;
            p.Vx *= 0.98f;
            p.Life -= p.Decay;
            if (p.Life <= 0f) particles.RemoveAt(i);
        }

        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            ripples[i].T += 0.05f;
            if (ripples[i].T >= 1f) ripples.RemoveAt(i);
        }

        if (shake > 0.3f) shake *= 0.88f;
        else shake = 0f;

        panel.Invalidate();
    }

    private void DrawBoard(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BgColor);
        float c = CellSize;

        if (shake > 0f)
            g.TranslateTransform((float)(rnd.NextDouble() - 0.5) * shake * 2f, (float)(rnd.NextDouble() - 0.5) * shake * 2f);

        if (!over && !aiThinking && hover >= 0 && board[hover] == '\0')
        {
            using var br = new SolidBrush(HoverColor);
            g.FillRectangle(br, (hover % 3) * c + 4, (hover / 3) * c + 4, c - 8, c - 8);
        }

        using (var grid = new Pen(GridColor, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            for (int k = 1; k <= 2; k++)
            {
                g.DrawLine(grid, k * c, 10, k * c, panel.Height - 10);
                g.DrawLine(grid, 10, k * c, panel.Width - 10, k * c);
            }
        }

        for (int i = 0; i < 9; i++)
            if (board[i] != '\0') DrawMark(g, i, c);

        if (winLine != null && lineProgress > 0f)
        {
            PointF a = CellCenter(winLine[0]), b = CellCenter(winLine[2]);
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            float ux = dx / len, uy = dy / len, ext = c * 0.3f;
            PointF s = new PointF(a.X - ux * ext, a.Y - uy * ext);
            PointF t = new PointF(b.X + ux * ext, b.Y + uy * ext);
            PointF end = new PointF(s.X + (t.X - s.X) * lineProgress, s.Y + (t.Y - s.Y) * lineProgress);
            using var pen = new Pen(Color.White, 8) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, s, end);
        }

        foreach (var r in ripples)
        {
            float radius = c * 0.15f + r.T * c * 0.45f;
            int alpha = (int)((1f - r.T) * 200f);
            using var pen = new Pen(Color.FromArgb(alpha, r.Color), 4f * (1f - r.T) + 1f);
            g.DrawEllipse(pen, r.Center.X - radius, r.Center.Y - radius, radius * 2, radius * 2);
        }

        foreach (var p in particles)
        {
            int alpha = (int)(Math.Max(0f, Math.Min(1f, p.Life)) * 255f);
            using var br = new SolidBrush(Color.FromArgb(alpha, p.Color));
            g.FillEllipse(br, p.X - p.Size / 2f, p.Y - p.Size / 2f, p.Size, p.Size);
        }
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private void DrawMark(Graphics g, int i, float c)
    {
        float left = (i % 3) * c + c * 0.25f, top = (i / 3) * c + c * 0.25f;
        float right = left + c * 0.5f, bottom = top + c * 0.5f;
        float p = progress[i];

        bool inWin = winLine != null && Array.IndexOf(winLine, i) >= 0;
        Color col = board[i] == 'X' ? XColor : OColor;
        if (inWin) col = (blink / 8) % 2 == 0 ? WinColor : Color.White;

        PointF center = CellCenter(i);
        float scale = 0.6f + 0.4f * EaseOutBack(Math.Min(p, 1f));
        var state = g.Save();
        g.TranslateTransform(center.X, center.Y);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-center.X, -center.Y);

        using (var pen = new Pen(col, 11) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            if (board[i] == 'X')
            {
                float a = Math.Min(p * 2f, 1f);
                float b = Math.Max(p * 2f - 1f, 0f);
                g.DrawLine(pen, left, top, left + (right - left) * a, top + (bottom - top) * a);
                if (b > 0f)
                    g.DrawLine(pen, right, top, right + (left - right) * b, top + (bottom - top) * b);
            }
            else if (p > 0f)
            {
                g.DrawArc(pen, left, top, right - left, bottom - top, -90f, 360f * p);
            }
        }

        g.Restore(state);
    }
}