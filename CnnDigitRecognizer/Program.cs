using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace CnnDigitRecognizer
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        private NeuralNetwork network = new NeuralNetwork();
        private Trainer trainer;

        private RichTextBox logBox = new RichTextBox();
        private PictureBox inputPicture = new PictureBox();
        private PictureBox featurePicture = new PictureBox();
        private Panel drawingPanel = new Panel();
        private Bitmap drawingBitmap;
        private Graphics drawingGraphics;
        private bool isDrawing = false;
        private Point lastPoint;
        private NumericUpDown epochBox = new NumericUpDown();
        private Label resultDigitLabel = new Label();
        private Label resultConfidenceLabel = new Label();
        private Label top1Label = new Label();
        private Label top2Label = new Label();
        private Label top3Label = new Label();

        private List<LabeledImage> trainData = new List<LabeledImage>();
        private List<LabeledImage> testData = new List<LabeledImage>();

        public MainForm()
        {
            trainer = new Trainer(network);
            Text = "Распознавание рукописных цифр - CNN";
            Width = 1200;
            Height = 750;
            StartPosition = FormStartPosition.CenterScreen;
            BuildUI();
            Log("Готово. Шаг 1: Создать данные → Шаг 2: Обучить → Шаг 3: Рисовать и распознавать");
        }

        private string GetClassName(int idx)
        {
            if (idx <= 9) return idx.ToString();           // 0-9
            if (idx <= 35) return ((char)('A' + idx - 10)).ToString(); // A-Z
            return "?";
        }

        private void BuildUI()
        {
            MenuStrip menu = new MenuStrip();
            ToolStripMenuItem fileMenu = new ToolStripMenuItem("Файл");
            //fileMenu.DropDownItems.Add("Загрузить изображение", null, (s, e) => LoadImage());
            fileMenu.DropDownItems.Add("Экспорт лога", null, (s, e) => ExportLog());
            fileMenu.DropDownItems.Add("Выход", null, (s, e) => Close());
            ToolStripMenuItem trainMenu = new ToolStripMenuItem("Обучение");
            trainMenu.DropDownItems.Add("Создать обучающие данные", null, (s, e) => GenerateTrainingData());
            trainMenu.DropDownItems.Add("Обучить сеть", null, (s, e) => Train());
            trainMenu.DropDownItems.Add("Сброс сети", null, (s, e) => Reset());
            trainMenu.DropDownItems.Add("Тест", null, (s, e) => Test());
            ToolStripMenuItem helpMenu = new ToolStripMenuItem("Справка");
            helpMenu.DropDownItems.Add("Инструкция", null, (s, e) => ShowHelp());
            helpMenu.DropDownItems.Add("О программе", null, (s, e) =>
                MessageBox.Show("CNN распознаватель рукописных цифр", "О программе"));
            menu.Items.Add(fileMenu);
            menu.Items.Add(trainMenu);
            menu.Items.Add(helpMenu);
            Controls.Add(menu);
            MainMenuStrip = menu;

            TableLayoutPanel mainPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 35, 10, 10),
                ColumnCount = 2
            };
            mainPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 480));
            mainPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(mainPanel);

            Panel leftPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            int y = 10;

            leftPanel.Controls.Add(new Label
            {
                Text = "Нарисуйте цифру (можно в любом месте):",
                Left = 10,
                Top = y,
                Width = 440,
                Font = new Font("Arial", 11, FontStyle.Bold)
            });
            y += 28;

            drawingPanel.BorderStyle = BorderStyle.FixedSingle;
            drawingPanel.BackColor = Color.Black;
            drawingPanel.Size = new Size(280, 280);
            drawingPanel.Location = new Point(80, y);
            drawingPanel.MouseDown += DrawingPanel_MouseDown;
            drawingPanel.MouseMove += DrawingPanel_MouseMove;
            drawingPanel.MouseUp += DrawingPanel_MouseUp;
            drawingPanel.Paint += DrawingPanel_Paint;
            leftPanel.Controls.Add(drawingPanel);

            drawingBitmap = new Bitmap(280, 280);
            drawingGraphics = Graphics.FromImage(drawingBitmap);
            drawingGraphics.Clear(Color.Black);
            drawingGraphics.SmoothingMode = SmoothingMode.AntiAlias;
            y += 290;

            Button clearBtn = new Button { Text = "Очистить", Left = 80, Top = y, Width = 130, Height = 35 };
            clearBtn.Click += (s, e) => ClearDrawing();
            leftPanel.Controls.Add(clearBtn);

            Button recognizeBtn = new Button
            {
                Text = "РАСПОЗНАТЬ!",
                Left = 230,
                Top = y,
                Width = 130,
                Height = 35,
                BackColor = Color.LightGreen
            };
            recognizeBtn.Click += (s, e) => RecognizeDrawing();
            leftPanel.Controls.Add(recognizeBtn);
            y += 50;

            Panel resultPanel = new Panel
            {
                Left = 30,
                Top = y,
                Width = 400,
                Height = 200,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White
            };
            leftPanel.Controls.Add(resultPanel);

            resultPanel.Controls.Add(new Label
            {
                Text = "РЕЗУЛЬТАТ",
                Left = 0,
                Top = 5,
                Width = 398,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Arial", 10, FontStyle.Bold),
                ForeColor = Color.Blue
            });
            resultDigitLabel = new Label
            {
                Text = "?",
                Left = 15,
                Top = 35,
                Width = 100,
                Height = 130,
                Font = new Font("Arial", 72, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.Red
            };
            resultPanel.Controls.Add(resultDigitLabel);
            resultPanel.Controls.Add(new Label
            {
                Text = "Уверенность:",
                Left = 130,
                Top = 45,
                Width = 250,
                Font = new Font("Arial", 9, FontStyle.Bold)
            });
            resultConfidenceLabel = new Label
            {
                Text = "0%",
                Left = 130,
                Top = 70,
                Width = 250,
                Font = new Font("Arial", 14, FontStyle.Bold),
                ForeColor = Color.Green
            };
            resultPanel.Controls.Add(resultConfidenceLabel);
            resultPanel.Controls.Add(new Label
            {
                Text = "Топ-3:",
                Left = 130,
                Top = 105,
                Width = 250,
                Font = new Font("Arial", 8, FontStyle.Bold)
            });
            top1Label = new Label { Left = 135, Top = 125, Width = 240, Font = new Font("Arial", 8) };
            top2Label = new Label { Left = 135, Top = 145, Width = 240, Font = new Font("Arial", 8) };
            top3Label = new Label { Left = 135, Top = 165, Width = 240, Font = new Font("Arial", 8) };
            resultPanel.Controls.Add(top1Label);
            resultPanel.Controls.Add(top2Label);
            resultPanel.Controls.Add(top3Label);
            y += 215;

            //Button loadBtn = new Button
            //{
            //    Text = "Загрузить изображение",
            //    Left = 30,
            //    Top = y,
            //    Width = 400,
            //    Height = 30
            //};
            //loadBtn.Click += (s, e) => LoadImage();
            //leftPanel.Controls.Add(loadBtn);
            //y += 40;

            GroupBox trainBox = new GroupBox
            {
                Text = "Обучение (36 классов: 0-9 и A-Z)",
                Left = 30,
                Top = y,
                Width = 400,
                Height = 115
            };
            leftPanel.Controls.Add(trainBox);
            int ty = 20;
            trainBox.Controls.Add(new Label { Text = "Эпохи:", Left = 15, Top = ty, Width = 50 });
            epochBox.Left = 70; epochBox.Top = ty; epochBox.Width = 80;
            epochBox.Minimum = 1; epochBox.Maximum = 10; epochBox.Value = 5;
            trainBox.Controls.Add(epochBox);
            ty += 28;

            Button genBtn = new Button
            {
                Text = "Создать данные",
                Left = 15,
                Top = ty,
                Width = 110,
                Height = 28
            };
            genBtn.Click += (s, e) => GenerateTrainingData();
            trainBox.Controls.Add(genBtn);

            Button trainBtn = new Button
            {
                Text = "Обучить",
                Left = 140,
                Top = ty,
                Width = 110,
                Height = 28,
                BackColor = Color.LightBlue
            };
            trainBtn.Click += (s, e) => Train();
            trainBox.Controls.Add(trainBtn);

            Button testBtn = new Button { Text = "Тест", Left = 265, Top = ty, Width = 110, Height = 28 };
            testBtn.Click += (s, e) => Test();
            trainBox.Controls.Add(testBtn);
            ty += 35;

            Button resetBtn = new Button
            {
                Text = "Сброс сети",
                Left = 15,
                Top = ty,
                Width = 360,
                Height = 28
            };
            resetBtn.Click += (s, e) => Reset();
            trainBox.Controls.Add(resetBtn);
            y += 130;

            leftPanel.Controls.Add(new Label { Text = "Лог:", Left = 30, Top = y, Width = 400 });
            y += 20;
            logBox.Left = 30; logBox.Top = y; logBox.Width = 400; logBox.Height = 80;
            logBox.ReadOnly = true; logBox.Font = new Font("Consolas", 7);
            leftPanel.Controls.Add(logBox);

            TableLayoutPanel rightPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2
            };
            rightPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            rightPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            rightPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            rightPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rightPanel.Controls.Add(new Label
            {
                Text = "Вход после препроцессинга (28x28)",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font, FontStyle.Bold)
            }, 0, 0);
            rightPanel.Controls.Add(new Label
            {
                Text = "Карта признаков (фильтр 0)",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font, FontStyle.Bold)
            }, 1, 0);
            inputPicture.Dock = DockStyle.Fill;
            inputPicture.BorderStyle = BorderStyle.FixedSingle;
            inputPicture.SizeMode = PictureBoxSizeMode.Zoom;
            inputPicture.BackColor = Color.Black;
            featurePicture.Dock = DockStyle.Fill;
            featurePicture.BorderStyle = BorderStyle.FixedSingle;
            featurePicture.SizeMode = PictureBoxSizeMode.Zoom;
            rightPanel.Controls.Add(inputPicture, 0, 1);
            rightPanel.Controls.Add(featurePicture, 1, 1);

            mainPanel.Controls.Add(leftPanel, 0, 0);
            mainPanel.Controls.Add(rightPanel, 1, 0);
        }

        private void DrawingPanel_MouseDown(object sender, MouseEventArgs e)
        {
            isDrawing = true;
            lastPoint = e.Location;
        }

        private void DrawingPanel_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isDrawing) return;
            using (Pen pen = new Pen(Color.White, 18))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                drawingGraphics.DrawLine(pen, lastPoint, e.Location);
            }
            lastPoint = e.Location;
            drawingPanel.Invalidate();
        }

        private void DrawingPanel_MouseUp(object sender, MouseEventArgs e) { isDrawing = false; }

        private void DrawingPanel_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.DrawImage(drawingBitmap, 0, 0);
        }

        private void ClearDrawing()
        {
            drawingGraphics.Clear(Color.Black);
            drawingPanel.Invalidate();
            resultDigitLabel.Text = "?";
            resultConfidenceLabel.Text = "0%";
            top1Label.Text = top2Label.Text = top3Label.Text = "";
            inputPicture.Image = null;
            featurePicture.Image = null;
        }

        // Препроцессинг: bbox → квадратный crop → 20×20 → центр 28×28
        // Такой же порядок применяется при генерации обучающих данных,
        // поэтому вход сети всегда выглядит одинаково.
        private double[,] PreprocessDrawing(Bitmap src)
        {
            int minX = src.Width, maxX = 0, minY = src.Height, maxY = 0;
            for (int py = 0; py < src.Height; py++)
                for (int px = 0; px < src.Width; px++)
                {
                    Color c = src.GetPixel(px, py);
                    double brightness = (c.R + c.G + c.B) / 3.0;
                    if (brightness > 40)
                    {
                        if (px < minX) minX = px;
                        if (px > maxX) maxX = px;
                        if (py < minY) minY = py;
                        if (py > maxY) maxY = py;
                    }
                }

            if (minX > maxX || minY > maxY) return new double[28, 28];

            int pad = 12;
            int cropX = Math.Max(0, minX - pad);
            int cropY = Math.Max(0, minY - pad);
            int cropW = Math.Min(src.Width - cropX, (maxX - minX + 1) + 2 * pad);
            int cropH = Math.Min(src.Height - cropY, (maxY - minY + 1) + 2 * pad);

            // Делаем квадрат
            int side = Math.Max(cropW, cropH);
            int offX = (side - cropW) / 2;
            int offY = (side - cropH) / 2;

            Bitmap square = new Bitmap(side, side);
            using (Graphics g = Graphics.FromImage(square))
            {
                g.Clear(Color.Black);
                g.DrawImage(src,
                    new Rectangle(offX, offY, cropW, cropH),
                    new Rectangle(cropX, cropY, cropW, cropH),
                    GraphicsUnit.Pixel);
            }

            // Масштабируем в 20×20, вставляем в 28×28 с отступом 4px
            Bitmap scaled = new Bitmap(20, 20);
            using (Graphics g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(square, 0, 0, 20, 20);
            }
            square.Dispose();

            double[,] result = new double[28, 28];
            for (int py = 0; py < 20; py++)
                for (int px = 0; px < 20; px++)
                {
                    Color c = scaled.GetPixel(px, py);
                    result[py + 4, px + 4] = (c.R + c.G + c.B) / (3.0 * 255.0);
                }
            scaled.Dispose();
            return result;
        }

        private void RecognizeDrawing()
        {
            double[,] pixels = PreprocessDrawing(drawingBitmap);
            inputPicture.Image = ImageRenderer.Render(pixels, 8);

            double[] result = network.Forward(pixels);
            int predictedClass = result.ArgMax(); // 0-35
            double conf = result[predictedClass];

            string label = GetClassName(predictedClass);
            resultDigitLabel.Text = label;
            resultConfidenceLabel.Text = $"{conf:P1}";

            Color col = conf > 0.8 ? Color.Green : conf > 0.5 ? Color.Orange : Color.Red;
            resultDigitLabel.ForeColor = col;
            resultConfidenceLabel.ForeColor = col;

            var top3 = result.Select((v, i) => new { Class = i, Name = GetClassName(i), Conf = v })
                             .OrderByDescending(x => x.Conf).Take(3).ToList();
            top1Label.Text = top3.Count > 0 ? $"{top3[0].Name}: {top3[0].Conf:P1}" : "";
            top2Label.Text = top3.Count > 1 ? $"{top3[1].Name}: {top3[1].Conf:P1}" : "";
            top3Label.Text = top3.Count > 2 ? $"{top3[2].Name}: {top3[2].Conf:P1}" : "";

            featurePicture.Image = ImageRenderer.Render(network.LastFeatureMap, 8);
            Log($"Распознано: {label} ({conf:P2})");
        }

        private void LoadImage()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp";
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    using (var orig = new Bitmap(dlg.FileName))
                    {
                        drawingGraphics.Clear(Color.Black);

                        Color corner = orig.GetPixel(0, 0);
                        bool whiteBack = (corner.R + corner.G + corner.B) > 600;

                        Bitmap src = whiteBack ? Invert(orig) : new Bitmap(orig);

                        drawingGraphics.DrawImage(src, 0, 0, 280, 280);
                        src.Dispose();

                        drawingPanel.Invalidate();
                        RecognizeDrawing();
                    }
                }
                catch (Exception ex) { Log($"Ошибка: {ex.Message}"); }
            }
        }

        private Bitmap Invert(Bitmap src)
        {
            Bitmap dst = new Bitmap(src.Width, src.Height);
            for (int py = 0; py < src.Height; py++)
                for (int px = 0; px < src.Width; px++)
                {
                    Color c = src.GetPixel(px, py);
                    dst.SetPixel(px, py, Color.FromArgb(255 - c.R, 255 - c.G, 255 - c.B));
                }
            return dst;
        }

        private void GenerateTrainingData()
        {
            trainData = DemoDataGenerator.Generate(3600); // 100 на каждый из 36 классов
            testData = DemoDataGenerator.Generate(720);
            Log($"Создано {trainData.Count} обучающих примеров (36 классов: 0-9 и A-Z). Нажмите 'Обучить'");
        }

        private void Train()
        {
            if (trainData.Count == 0) { Log("Сначала создайте данные!"); return; }
            int epochs = (int)epochBox.Value;
            Log($"Обучение {epochs} эпох...");
            for (int ep = 1; ep <= epochs; ep++)
            {
                double lr = 0.01 / (1 + ep * 0.1);
                TrainResult r = trainer.TrainEpoch(trainData, lr);
                Log($"Эпоха {ep}/{epochs}: точность={r.Accuracy:P2}, ошибка={r.Loss:F4}");
                Application.DoEvents();
            }
            Log("Обучение завершено! Теперь рисуйте цифры.");
        }

        private void Test()
        {
            if (testData.Count == 0) { Log("Нет тестовых данных!"); return; }
            TrainResult r = trainer.Evaluate(testData);
            Log($"Тест: точность={r.Accuracy:P2}, ошибка={r.Loss:F4}");

            // Точность по каждому классу
            var perClassCorrect = new int[36];
            var perClassTotal = new int[36];
            foreach (var item in testData)
            {
                double[] pred = network.Forward(item.Pixels);
                if (pred.ArgMax() == item.Label) perClassCorrect[item.Label]++;
                perClassTotal[item.Label]++;
            }

            Log("Точность по классам:");
            for (int i = 0; i < 36; i++)
            {
                if (perClassTotal[i] > 0)
                {
                    string name = i <= 9 ? i.ToString() : ((char)('A' + i - 10)).ToString();
                    double acc = (double)perClassCorrect[i] / perClassTotal[i];
                    Log($"  {name}: {acc:P2}");
                }
            }
        }

        private void Reset()
        {
            network.Reset();
            Log("Сеть сброшена");
            ClearDrawing();
        }

        private void ExportLog()
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "Text files|*.txt";
                dlg.FileName = $"cnn_log_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    System.IO.File.WriteAllText(dlg.FileName, logBox.Text);
                    MessageBox.Show("Лог сохранён!");
                }
            }
        }

        private void ShowHelp()
        {
            MessageBox.Show(
                "ИНСТРУКЦИЯ:\n\n" +
                "1. Нажмите 'Создать данные'\n" +
                "2. Нажмите 'Обучить' (10 эпох достаточно)\n" +
                "3. Рисуйте цифру в любом месте поля\n" +
                "4. Нажмите 'РАСПОЗНАТЬ!'\n\n" +
                "Цифра автоматически центрируется\n" +
                "и нормализуется перед подачей в сеть.",
                "Инструкция");
        }

        private void Log(string msg)
        {
            logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
            logBox.ScrollToCaret();
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  DATA TYPES
    // ─────────────────────────────────────────────────────────────────
    public class LabeledImage
    {
        public int Label;
        public double[,] Pixels; // всегда 28×28, белое на чёрном
        public LabeledImage(int l, double[,] p) { Label = l; Pixels = p; }
    }

    public class TrainResult
    {
        public double Accuracy, Loss;
        public TrainResult(double a, double l) { Accuracy = a; Loss = l; }
    }

    // ─────────────────────────────────────────────────────────────────
    //  TRAINER
    // ─────────────────────────────────────────────────────────────────
    public class Trainer
    {
        private NeuralNetwork net;
        public Trainer(NeuralNetwork n) { net = n; }

        private static void Shuffle<T>(IList<T> list)
        {
            Random rng = new Random();

            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        public TrainResult TrainEpoch(List<LabeledImage> data, double lr)
        {
            int correct = 0; double loss = 0;
            Shuffle(data);
            foreach (var item in data)
            {
                double[] pred = net.Forward(item.Pixels);
                loss += Loss.CrossEntropy(pred, item.Label);
                if (pred.ArgMax() == item.Label) correct++;
                net.Backward(item.Label, lr);
            }
            return new TrainResult((double)correct / data.Count, loss / data.Count);
        }

        public TrainResult Evaluate(List<LabeledImage> data)
        {
            int correct = 0; double loss = 0;
            foreach (var item in data)
            {
                double[] pred = net.Forward(item.Pixels);
                loss += Loss.CrossEntropy(pred, item.Label);
                if (pred.ArgMax() == item.Label) correct++;
            }
            return new TrainResult((double)correct / data.Count, loss / data.Count);
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  NEURAL NETWORK
    //  Архитектура:
    //   Conv1(1→16, 3×3) → ReLU → Pool(2×2)   вход 28×28 → 26×26 → 13×13
    //   Conv2(16→32, 3×3) → ReLU → Pool(2×2)  13×13 → 11×11 → 5×5
    //   FC(32*5*5=800 → 128) → ReLU
    //   FC(128 → 10) → Softmax
    // ─────────────────────────────────────────────────────────────────
    public class NeuralNetwork
    {
        // Первый слой: 1 входной канал → 16 выходных
        private Conv2DLayer conv1 = new Conv2DLayer(1, 8, 3, seed: 1);
        // Второй слой: 16 входных каналов → 32 выходных
        private Conv2DLayer conv2 = new Conv2DLayer(8, 16, 3, seed: 2);
        private MaxPoolLayer pool1 = new MaxPoolLayer(2);
        private MaxPoolLayer pool2 = new MaxPoolLayer(2);
        private FullyConnectedLayer fc1 = new FullyConnectedLayer(16 * 5 * 5, 64, seed: 3);
        private FullyConnectedLayer fc2 = new FullyConnectedLayer(64, 36, seed: 4);

        // Сохранённые значения для backprop
        private double[,,] afterConv1, afterRelu1, afterPool1;
        private double[,,] afterConv2, afterRelu2, afterPool2;
        private double[] afterFc1, afterFc1Relu, afterOut;

        public double[,] LastFeatureMap = new double[26, 26];

        public double[] Forward(double[,] input28x28)
        {
            // Оборачиваем 2D вход в 3D тензор [1 канал, H, W]
            double[,,] in3d = Wrap2D(input28x28);

            Normalize(in3d);

            afterConv1 = conv1.Forward(in3d);                      // [16, 26, 26]
            afterRelu1 = Relu3D(afterConv1);
            afterPool1 = pool1.Forward(afterRelu1);                 // [16, 13, 13]
            LastFeatureMap = GetChannel(afterRelu1, 0);             // для визуализации

            afterConv2 = conv2.Forward(afterPool1);                 // [32, 11, 11]
            afterRelu2 = Relu3D(afterConv2);
            afterPool2 = pool2.Forward(afterRelu2);                 // [32,  5,  5]

            double[] flat = Flatten(afterPool2);                    // 800
            afterFc1 = fc1.Forward(flat);                       // 128
            afterFc1Relu = afterFc1;
            afterOut = fc2.Forward(afterFc1Relu);               // 10
            afterOut = Softmax(afterOut);
            return afterOut;
        }

        private static void Normalize(double[,,] t)
        {
            double mean = 0;
            double std = 0;
            int count = t.Length;

            foreach (var v in t)
                mean += v;

            mean /= count;

            foreach (var v in t)
                std += (v - mean) * (v - mean);

            std = Math.Sqrt(std / count) + 1e-8;

            for (int c = 0; c < t.GetLength(0); c++)
                for (int y = 0; y < t.GetLength(1); y++)
                    for (int x = 0; x < t.GetLength(2); x++)
                        t[c, y, x] = (t[c, y, x] - mean) / std;
        }

        public void Backward(int label, double lr)
        {
            // Градиент от softmax+crossentropy
            double[] dOut = (double[])afterOut.Clone();
            dOut[label] -= 1.0;

            // FC2
            double[] dFc1Relu = fc2.Backward(dOut, lr);
            // ReLU после FC1
            double[] dFc1 = ReluVecBack(afterFc1, dFc1Relu);
            // FC1
            double[] dFlat = fc1.Backward(dFc1, lr);

            // Unflatten → pool2 → relu2 → conv2
            double[,,] dPool2 = Unflatten(dFlat, 32, 5, 5);
            double[,,] dRelu2 = pool2.Backward(dPool2);
            double[,,] dConv2 = ReluBack3D(afterConv2, dRelu2);
            double[,,] dPool1 = conv2.Backward(dConv2, lr);

            // pool1 → relu1 → conv1
            double[,,] dRelu1 = pool1.Backward(dPool1);
            double[,,] dConv1 = ReluBack3D(afterConv1, dRelu1);
            conv1.Backward(dConv1, lr);   // градиент по входу не нужен (первый слой)
        }

        public void Reset()
        {
            conv1 = new Conv2DLayer(1, 16, 3, seed: 1);
            conv2 = new Conv2DLayer(16, 32, 3, seed: 2);
            pool1 = new MaxPoolLayer(2);
            pool2 = new MaxPoolLayer(2);
            fc1 = new FullyConnectedLayer(32 * 5 * 5, 128, seed: 3);
            fc2 = new FullyConnectedLayer(128, 36, seed: 4); // 36 классов
        }

        // ── вспомогательные методы ──────────────────────────────────
        private static double[,,] Wrap2D(double[,] m)
        {
            int h = m.GetLength(0), w = m.GetLength(1);
            double[,,] t = new double[1, h, w];
            for (int i = 0; i < h; i++)
                for (int j = 0; j < w; j++)
                    t[0, i, j] = m[i, j];
            return t;
        }

        private static double[,,] Relu3D(double[,,] x)
        {
            int c = x.GetLength(0), h = x.GetLength(1), w = x.GetLength(2);
            double[,,] r = new double[c, h, w];
            for (int ci = 0; ci < c; ci++)
                for (int i = 0; i < h; i++)
                    for (int j = 0; j < w; j++)
                        r[ci, i, j] = x[ci, i, j] > 0 ? x[ci, i, j] : 0;
            return r;
        }

        private static double[,,] ReluBack3D(double[,,] x, double[,,] g)
        {
            int c = x.GetLength(0), h = x.GetLength(1), w = x.GetLength(2);
            double[,,] r = new double[c, h, w];
            for (int ci = 0; ci < c; ci++)
                for (int i = 0; i < h; i++)
                    for (int j = 0; j < w; j++)
                        r[ci, i, j] = x[ci, i, j] > 0 ? g[ci, i, j] : 0;
            return r;
        }

        private static double[] ReluVec(double[] x)
        {
            double[] r = new double[x.Length];
            for (int i = 0; i < x.Length; i++) r[i] = x[i] > 0 ? x[i] : 0;
            return r;
        }

        private static double[] ReluVecBack(double[] x, double[] g)
        {
            double[] r = new double[x.Length];
            for (int i = 0; i < x.Length; i++) r[i] = x[i] > 0 ? g[i] : 0;
            return r;
        }

        private static double[] Softmax(double[] x)
        {
            double max = x.Max();
            double[] e = x.Select(v => Math.Exp(v - max)).ToArray();
            double s = e.Sum();
            return e.Select(v => v / s).ToArray();
        }

        private static double[] Flatten(double[,,] t)
        {
            double[] r = new double[t.Length];
            int idx = 0;
            for (int c = 0; c < t.GetLength(0); c++)
                for (int i = 0; i < t.GetLength(1); i++)
                    for (int j = 0; j < t.GetLength(2); j++)
                        r[idx++] = t[c, i, j];
            return r;
        }

        private static double[,,] Unflatten(double[] v, int c, int h, int w)
        {
            double[,,] t = new double[c, h, w];
            int idx = 0;
            for (int ci = 0; ci < c; ci++)
                for (int i = 0; i < h; i++)
                    for (int j = 0; j < w; j++)
                        t[ci, i, j] = v[idx++];
            return t;
        }

        private static double[,] GetChannel(double[,,] t, int ch)
        {
            int h = t.GetLength(1), w = t.GetLength(2);
            double[,] r = new double[h, w];
            for (int i = 0; i < h; i++)
                for (int j = 0; j < w; j++)
                    r[i, j] = t[ch, i, j];
            return r;
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  CONV2D LAYER  — работает с 3D тензором [channels, H, W]
    //  Веса: [outFilters, inChannels, filterH, filterW]
    // ─────────────────────────────────────────────────────────────────
    public class Conv2DLayer
    {
        private readonly int outF, inC, fSize;
        private double[,,,] W;   // [outF, inC, fSize, fSize]
        private double[] b;      // [outF]
        private double[,,] lastIn; // сохранённый вход [inC, H, W]

        public Conv2DLayer(int inChannels, int outFilters, int filterSize, int seed = 42)
        {
            inC = inChannels; outF = outFilters; fSize = filterSize;
            W = new double[outF, inC, fSize, fSize];
            b = new double[outF];
            var rng = new Random(seed);
            double scale = Math.Sqrt(2.0 / (inC * fSize * fSize)); // He init
            for (int f = 0; f < outF; f++)
                for (int c = 0; c < inC; c++)
                    for (int i = 0; i < fSize; i++)
                        for (int j = 0; j < fSize; j++)
                            W[f, c, i, j] = (rng.NextDouble() * 2 - 1) * scale;
        }

        // Вход:  [inC,  inH,  inW]
        // Выход: [outF, outH, outW]   outH = inH - fSize + 1
        public double[,,] Forward(double[,,] input)
        {
            lastIn = input;
            int inH = input.GetLength(1), inW = input.GetLength(2);
            int outH = inH - fSize + 1, outW = inW - fSize + 1;
            double[,,] output = new double[outF, outH, outW];

            for (int f = 0; f < outF; f++)
                for (int y = 0; y < outH; y++)
                    for (int x = 0; x < outW; x++)
                    {
                        double sum = b[f];
                        for (int c = 0; c < inC; c++)
                            for (int i = 0; i < fSize; i++)
                                for (int j = 0; j < fSize; j++)
                                    sum += input[c, y + i, x + j] * W[f, c, i, j];
                        output[f, y, x] = sum;
                    }
            return output;
        }

        // gradOut: [outF, outH, outW]
        // возвращает градиент по входу: [inC, inH, inW]  (нужен для предыдущего слоя)
        public double[,,] Backward(double[,,] gradOut, double lr)
        {
            int outH = gradOut.GetLength(1), outW = gradOut.GetLength(2);
            int inH = lastIn.GetLength(1), inW = lastIn.GetLength(2);

            double[,,,] dW = new double[outF, inC, fSize, fSize];
            double[] db = new double[outF];
            double[,,] dIn = new double[inC, inH, inW];

            for (int f = 0; f < outF; f++)
                for (int y = 0; y < outH; y++)
                    for (int x = 0; x < outW; x++)
                    {
                        double g = gradOut[f, y, x];
                        db[f] += g;
                        for (int c = 0; c < inC; c++)
                            for (int i = 0; i < fSize; i++)
                                for (int j = 0; j < fSize; j++)
                                {
                                    dW[f, c, i, j] += lastIn[c, y + i, x + j] * g;
                                    dIn[c, y + i, x + j] += W[f, c, i, j] * g;
                                }
                    }

            // Обновляем параметры
            for (int f = 0; f < outF; f++)
            {
                b[f] -= lr * db[f];
                for (int c = 0; c < inC; c++)
                    for (int i = 0; i < fSize; i++)
                        for (int j = 0; j < fSize; j++)
                            W[f, c, i, j] -= lr * dW[f, c, i, j];
            }

            return dIn;
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  MAX POOL LAYER  — работает с 3D тензором [C, H, W]
    // ─────────────────────────────────────────────────────────────────
    public class MaxPoolLayer
    {
        private readonly int size;
        private double[,,] lastIn;
        private int[,,] argY, argX;

        public MaxPoolLayer(int poolSize) { size = poolSize; }

        public double[,,] Forward(double[,,] input)
        {
            lastIn = input;
            int ch = input.GetLength(0);
            int outH = input.GetLength(1) / size;
            int outW = input.GetLength(2) / size;
            double[,,] output = new double[ch, outH, outW];
            argY = new int[ch, outH, outW];
            argX = new int[ch, outH, outW];

            for (int c = 0; c < ch; c++)
                for (int y = 0; y < outH; y++)
                    for (int x = 0; x < outW; x++)
                    {
                        double max = double.NegativeInfinity;
                        for (int i = 0; i < size; i++)
                            for (int j = 0; j < size; j++)
                            {
                                int yy = y * size + i, xx = x * size + j;
                                if (input[c, yy, xx] > max)
                                {
                                    max = input[c, yy, xx];
                                    argY[c, y, x] = yy;
                                    argX[c, y, x] = xx;
                                }
                            }
                        output[c, y, x] = max;
                    }
            return output;
        }

        public double[,,] Backward(double[,,] gradOut)
        {
            double[,,] g = new double[
                lastIn.GetLength(0), lastIn.GetLength(1), lastIn.GetLength(2)];
            int ch = gradOut.GetLength(0);
            int outH = gradOut.GetLength(1), outW = gradOut.GetLength(2);
            for (int c = 0; c < ch; c++)
                for (int y = 0; y < outH; y++)
                    for (int x = 0; x < outW; x++)
                        g[c, argY[c, y, x], argX[c, y, x]] += gradOut[c, y, x];
            return g;
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  FULLY CONNECTED LAYER
    // ─────────────────────────────────────────────────────────────────
    public class FullyConnectedLayer
    {
        private double[,] W;
        private double[] b;
        private double[] lastIn;

        public FullyConnectedLayer(int inSize, int outSize, int seed = 42)
        {
            W = new double[outSize, inSize];
            b = new double[outSize];
            var rng = new Random(seed);
            double scale = Math.Sqrt(2.0 / inSize);
            for (int i = 0; i < outSize; i++)
                for (int j = 0; j < inSize; j++)
                    W[i, j] = (rng.NextDouble() * 2 - 1) * scale;
        }

        public double[] Forward(double[] input)
        {
            lastIn = input;
            double[] output = new double[b.Length];
            for (int i = 0; i < output.Length; i++)
            {
                double s = b[i];
                for (int j = 0; j < input.Length; j++) s += W[i, j] * input[j];
                output[i] = s;
            }
            return output;
        }

        // Возвращает градиент по входу
        public double[] Backward(double[] gradOut, double lr)
        {
            double[] gradIn = new double[lastIn.Length];
            for (int i = 0; i < gradOut.Length; i++)
            {
                double g = gradOut[i];
                for (int j = 0; j < lastIn.Length; j++)
                {
                    gradIn[j] += W[i, j] * g;
                    W[i, j] -= lr * g * lastIn[j];
                }
                b[i] -= lr * g;
            }
            return gradIn;
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  LOSS
    // ─────────────────────────────────────────────────────────────────
    public static class Loss
    {
        public static double CrossEntropy(double[] p, int label)
            => -Math.Log(Math.Max(p[label], 1e-12));
    }

    // ─────────────────────────────────────────────────────────────────
    //  DATA GENERATOR
    //  Цифры рисуются в 20×20, вставляются в центр 28×28 (отступ 4px)
    //  — точно как PreprocessDrawing в UI, поэтому распределения совпадают.
    // ─────────────────────────────────────────────────────────────────
    public static class DemoDataGenerator
    {
        public static List<LabeledImage> Generate(int count)
        {
            var rng = new Random(42);
            var data = new List<LabeledImage>();
            for (int n = 0; n < count; n++)
            {
                int label = n % 36; // 0-35: 0-9 цифры, 10-35 буквы
                data.Add(new LabeledImage(label, MakeSample(label, rng)));
            }
            return data;
        }

        private static double[,] MakeSample(int label, Random rng)
        {
            double[,] inner = new double[20, 20];

            if (label <= 9)
                DrawDigit(inner, label);
            else
                DrawLetter(inner, label - 10); // буквы A-Z (0-25)

            Thicken(inner);

            int ox = rng.Next(-2, 3);
            int oy = rng.Next(-2, 3);
            double sc = 0.85 + rng.NextDouble() * 0.3;
            double ang = (rng.NextDouble() * 24 - 12) * Math.PI / 180.0;

            inner = Transform(inner, ox, oy, sc, ang);
            AddNoise(inner, rng, 0.04);

            double[,] result = new double[28, 28];
            for (int y = 0; y < 20; y++)
                for (int x = 0; x < 20; x++)
                    result[y + 4, x + 4] = inner[y, x];
            return result;
        }

        // Рисование букв A-Z
        private static void DrawLetter(double[,] p, int letter)
        {
            int x1 = 3, x2 = 16, xm = 10, y1 = 2, y2 = 17, ym = 10;

            if (letter == 0) // A
            {
                Line(p, x1, y2, xm, y1);
                Line(p, xm, y1, x2, y2);
                Line(p, x1 + 2, ym, x2 - 2, ym);
            }
            else if (letter == 1) // B
            {
                Line(p, x1, y1, x1, y2);
                Rect(p, x1, y1, x2 - 2, ym);
                Rect(p, x1, ym, x2 - 2, y2);
            }
            else if (letter == 2) // C
            {
                Rect(p, x1, y1, x2, y2);
            }
            else if (letter == 3) // D
            {
                Line(p, x1, y1, x1, y2);
                Rect(p, x1, y1, x2 - 1, y2);
            }
            else if (letter == 4) // E
            {
                Line(p, x2, y1, x1, y1);
                Line(p, x1, y1, x1, y2);
                Line(p, x1, ym, x2 - 1, ym);
                Line(p, x1, y2, x2, y2);
            }
            else if (letter == 5) // F
            {
                Line(p, x2, y1, x1, y1);
                Line(p, x1, y1, x1, y2);
                Line(p, x1, ym, x2 - 1, ym);
            }
            else if (letter == 6) // G
            {
                Rect(p, x1, y1, x2, y2 - 1);
                Line(p, xm + 2, ym + 2, x2, ym + 2);
            }
            else if (letter == 7) // H
            {
                Line(p, x1, y1, x1, y2);
                Line(p, x2, y1, x2, y2);
                Line(p, x1, ym, x2, ym);
            }
            else if (letter == 8) // I
            {
                Line(p, x1, y1, x2, y1);
                Line(p, xm, y1, xm, y2);
                Line(p, x1, y2, x2, y2);
            }
            else if (letter == 9) // J
            {
                Line(p, x2, y1, x2, y2 - 2);
                Line(p, x2, y2 - 2, xm, y2);
                Line(p, x1, y2, xm, y2);
                Line(p, x1, y1, x2, y1);
            }
            else if (letter == 10) // K
            {
                Line(p, x1, y1, x1, y2);
                Line(p, x1, ym, x2, y1);
                Line(p, x1, ym, x2, y2);
            }
            else if (letter == 11) // L
            {
                Line(p, x1, y1, x1, y2);
                Line(p, x1, y2, x2, y2);
            }
            else if (letter == 12) // M
            {
                Line(p, x1, y2, x1, y1);
                Line(p, x1, y1, xm, ym + 2);
                Line(p, xm, ym + 2, x2, y1);
                Line(p, x2, y1, x2, y2);
            }
            else if (letter == 13) // N
            {
                Line(p, x1, y2, x1, y1);
                Line(p, x1, y1, x2, y2);
                Line(p, x2, y1, x2, y2);
            }
            else if (letter == 14) // O
            {
                Rect(p, x1, y1, x2, y2);
            }
            else if (letter == 15) // P
            {
                Line(p, x1, y1, x1, y2);
                Rect(p, x1, y1, x2, ym);
            }
            else if (letter == 16) // Q
            {
                Rect(p, x1, y1, x2, y2 - 2);
                Line(p, xm + 2, y2 - 2, x2 + 1, y2);
            }
            else if (letter == 17) // R
            {
                Line(p, x1, y1, x1, y2);
                Rect(p, x1, y1, x2, ym);
                Line(p, x1 + 2, ym + 1, x2, y2);
            }
            else if (letter == 18) // S
            {
                Line(p, x2, y1, x1, y1);
                Line(p, x1, y1, x1, ym);
                Line(p, x1, ym, x2, ym);
                Line(p, x2, ym, x2, y2);
                Line(p, x1, y2, x2, y2);
            }
            else if (letter == 19) // T
            {
                Line(p, x1, y1, x2, y1);
                Line(p, xm, y1, xm, y2);
            }
            else if (letter == 20) // U
            {
                Line(p, x1, y1, x1, y2 - 2);
                Line(p, x1, y2 - 2, xm, y2);
                Line(p, xm, y2, x2, y2 - 2);
                Line(p, x2, y1, x2, y2 - 2);
            }
            else if (letter == 21) // V
            {
                Line(p, x1, y1, xm, y2);
                Line(p, xm, y2, x2, y1);
            }
            else if (letter == 22) // W
            {
                Line(p, x1, y1, x1 + 3, y2);
                Line(p, x1 + 3, y2, xm, y1 + 3);
                Line(p, xm, y1 + 3, x2 - 3, y2);
                Line(p, x2 - 3, y2, x2, y1);
            }
            else if (letter == 23) // X
            {
                Line(p, x1, y1, x2, y2);
                Line(p, x2, y1, x1, y2);
            }
            else if (letter == 24) // Y
            {
                Line(p, x1, y1, xm, ym);
                Line(p, xm, ym, x2, y1);
                Line(p, xm, ym, xm, y2);
            }
            else if (letter == 25) // Z
            {
                Line(p, x1, y1, x2, y1);
                Line(p, x2, y1, x1, y2);
                Line(p, x1, y2, x2, y2);
            }
            else // остальные буквы - простая вертикальная линия
            {
                Line(p, xm, y1, xm, y2);
            }
        }

        // Рисование цифр (оставляем как было)
        private static void DrawDigit(double[,] p, int d)
        {
            int x1 = 3, x2 = 16, xm = 10, y1 = 2, y2 = 17, ym = 10;
            if (d == 0) { Rect(p, x1, y1, x2, y2); }
            else if (d == 1) { Line(p, xm, y1, xm, y2); }
            else if (d == 2)
            {
                Line(p, x1, y1, x2, y1); Line(p, x2, y1, x2, ym);
                Line(p, x2, ym, x1, ym); Line(p, x1, ym, x1, y2);
                Line(p, x1, y2, x2, y2);
            }
            else if (d == 3)
            {
                Line(p, x1, y1, x2, y1); Line(p, x2, y1, x2, y2);
                Line(p, x1, ym, x2, ym); Line(p, x1, y2, x2, y2);
            }
            else if (d == 4)
            {
                Line(p, x1, y1, x1, ym); Line(p, x1, ym, x2, ym);
                Line(p, x2, y1, x2, y2);
            }
            else if (d == 5)
            {
                Line(p, x2, y1, x1, y1); Line(p, x1, y1, x1, ym);
                Line(p, x1, ym, x2, ym); Line(p, x2, ym, x2, y2);
                Line(p, x1, y2, x2, y2);
            }
            else if (d == 6)
            {
                Line(p, x2, y1, x1, y1); Line(p, x1, y1, x1, y2);
                Line(p, x1, y2, x2, y2); Line(p, x2, y2, x2, ym);
                Line(p, x1, ym, x2, ym);
            }
            else if (d == 7) { Line(p, x1, y1, x2, y1); Line(p, x2, y1, xm, y2); }
            else if (d == 8) { Rect(p, x1, y1, x2, y2); Line(p, x1, ym, x2, ym); }
            else if (d == 9)
            {
                Rect(p, x1, y1, x2, ym); Line(p, x2, ym, x2, y2);
                Line(p, x1, y2, x2, y2);
            }
        }

        // Остальные вспомогательные методы (Rect, Line, Set, Thicken, Transform, AddNoise) остаются без изменений
        private static void Rect(double[,] p, int x1, int y1, int x2, int y2)
        {
            for (int x = x1; x <= x2; x++) { Set(p, x, y1); Set(p, x, y2); }
            for (int y = y1; y <= y2; y++) { Set(p, x1, y); Set(p, x2, y); }
        }

        private static void Line(double[,] p, int x1, int y1, int x2, int y2)
        {
            int dx = Math.Abs(x2 - x1), dy = Math.Abs(y2 - y1);
            int sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
            int err = dx - dy, x = x1, y = y1;
            while (true)
            {
                Set(p, x, y);
                if (x == x2 && y == y2) break;
                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; x += sx; }
                if (e2 < dx) { err += dx; y += sy; }
            }
        }

        private static void Set(double[,] p, int x, int y)
        {
            if (x >= 0 && x < p.GetLength(1) && y >= 0 && y < p.GetLength(0))
                p[y, x] = 1.0;
        }

        private static void Thicken(double[,] p)
        {
            int H = p.GetLength(0), W = p.GetLength(1);
            double[,] tmp = new double[H, W];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (p[y, x] > 0.5)
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if (y + dy >= 0 && y + dy < H && x + dx >= 0 && x + dx < W)
                                    tmp[y + dy, x + dx] = 1.0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (tmp[y, x] > 0) p[y, x] = 1.0;
        }

        private static double[,] Transform(double[,] src, int ox, int oy, double scale, double angle)
        {
            int H = src.GetLength(0), W = src.GetLength(1);
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            double cx = W / 2.0, cy = H / 2.0;
            double[,] dst = new double[H, W];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double dx = x - cx, dy = y - cy;
                    int sx = (int)(cos * dx / scale + sin * dy / scale + cx - ox);
                    int sy = (int)(-sin * dx / scale + cos * dy / scale + cy - oy);
                    if (sx >= 0 && sx < W && sy >= 0 && sy < H)
                        dst[y, x] = src[sy, sx];
                }
            return dst;
        }

        private static void AddNoise(double[,] p, Random rng, double level)
        {
            int H = p.GetLength(0), W = p.GetLength(1);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    p[y, x] = Math.Max(0, Math.Min(1, p[y, x] + (rng.NextDouble() - 0.5) * level));
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  UTILITIES
    // ─────────────────────────────────────────────────────────────────
    public static class ImageRenderer
    {
        public static Bitmap Render(double[,] m, int scale)
        {
            int h = m.GetLength(0), w = m.GetLength(1);
            Bitmap bmp = new Bitmap(w * scale, h * scale);
            double mn = m.Cast<double>().Min();
            double mx = m.Cast<double>().Max();
            double rng = Math.Max(mx - mn, 1e-9);
            using (Graphics g = Graphics.FromImage(bmp))
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int c = (int)(255 * (m[y, x] - mn) / rng);
                        using (Brush br = new SolidBrush(Color.FromArgb(c, c, c)))
                            g.FillRectangle(br, x * scale, y * scale, scale, scale);
                    }
            return bmp;
        }
    }

    public static class ArrayExtensions
    {
        public static int ArgMax(this double[] v)
        {
            int best = 0;
            for (int i = 1; i < v.Length; i++)
                if (v[i] > v[best]) best = i;
            return best;
        }
    }
}