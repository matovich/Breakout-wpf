using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace BreakoutGame
{
    public partial class MainWindow : Window
    {
        private Ellipse? _ball;
        private Rectangle? _paddle;
        private List<Rectangle> _bricks = new List<Rectangle>();
        private double _ballX;
        private double _ballY;
        private double _ballSpeedX = 160;
        private double _ballSpeedY = -160;
        private double _paddleX;
        private int _score = 0;
        private bool _isGameOver = false;
        private bool _hasWon = false;
        private TimeSpan _lastRenderTime = TimeSpan.Zero;
        private const double MaxPaddleBounceAngle = Math.PI / 3;
        private readonly Random _random = new Random();
        private readonly List<FireworkRocket> _rockets = new List<FireworkRocket>();
        private readonly List<FireworkParticle> _particles = new List<FireworkParticle>();
        private double _fireworkSpawnTimer;
        private double _celebrationTime;
        private TextBlock? _winText;

        public MainWindow()
        {
            InitializeComponent();
            InitializeGame();
        }

        private void InitializeGame()
        {
            _score = 0;
            _isGameOver = false;
            _hasWon = false;
            _lastRenderTime = TimeSpan.Zero;
            _ballSpeedX = 160;
            _ballSpeedY = -160;
            _fireworkSpawnTimer = 0;
            _celebrationTime = 0;
            _rockets.Clear();
            _particles.Clear();
            _winText = null;
            ScoreText.Text = $"Score: {_score}";

            GameCanvas.Children.Clear();

            // Create Paddle
            _paddle = new Rectangle
            {
                Width = 100,
                Height = 20,
                Fill = Brushes.Cyan
            };
            _paddle.Margin = new Thickness(0);
            _paddleX = 350; // Initial position
            Canvas.SetTop(_paddle, 560);
            Canvas.SetLeft(_paddle, _paddleX);
            GameCanvas.Children.Add(_paddle);

            // Create Ball
            _ball = new Ellipse
            {
                Width = 15,
                Height = 15,
                Fill = Brushes.Yellow
            };
            _ballX = 400;
            _ballY = 300;
            Canvas.SetLeft(_ball, _ballX);
            Canvas.SetTop(_ball, _ballY);
            GameCanvas.Children.Add(_ball);

            // Create Bricks
            _bricks.Clear();
            int rows = 6;
            int cols = 8;
            double brickWidth = 80;
            double brickHeight = 30;
            double padding = 10;
            double startX = 40;
            double startY = 50;

            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    var brick = new Rectangle
                    {
                        Width = brickWidth,
                        Height = brickHeight,
                        Fill = GetBrickColor(i, j)
                    };
                    Canvas.SetLeft(brick, startX + j * (brickWidth + padding));
                    Canvas.SetTop(brick, startY + i * (brickHeight + padding));
                    _bricks.Add(brick);
                    GameCanvas.Children.Add(brick);
                }
            }

            CompositionTarget.Rendering += GameLoop;
        }

        private Brush GetBrickColor(int row, int col)
        {
            Brush[] colors = {
                Brushes.Red, Brushes.Orange, Brushes.Yellow,
                Brushes.Green, Brushes.Blue, Brushes.Purple
            };
            return colors[row % colors.Length];
        }

        private void GameLoop(object? sender, EventArgs e)
        {
            if (e is not RenderingEventArgs renderingArgs) return;

            // CompositionTarget.Rendering can fire more than once for the same frame,
            // and extra UI updates (such as mouse-driven paddle movement) can raise it
            // more often. Skip duplicate timestamps and move the ball by elapsed time.
            if (renderingArgs.RenderingTime == _lastRenderTime)
                return;

            double deltaTime = _lastRenderTime == TimeSpan.Zero
                ? 1.0 / 60.0
                : (renderingArgs.RenderingTime - _lastRenderTime).TotalSeconds;
            _lastRenderTime = renderingArgs.RenderingTime;

            if (deltaTime <= 0)
                return;
            if (deltaTime > 0.05)
                deltaTime = 0.05;

            if (_hasWon)
            {
                UpdateFireworks(deltaTime);
                return;
            }

            if (_isGameOver) return;

            UpdateBallPosition(deltaTime);
            CheckCollisions();

            if (_bricks.Count == 0)
            {
                StartWinCelebration();
                return;
            }

            if (CheckGameOver())
            {
                _isGameOver = true;
                MessageBox.Show($"Game Over! Final Score: {_score}");
            }
        }

        private void UpdateBallPosition(double deltaTime)
        {
            if (GameCanvas.ActualWidth <= 0 || GameCanvas.ActualHeight <= 0 || _ball == null || _paddle == null)
                return;

            _ballX += _ballSpeedX * deltaTime;
            _ballY += _ballSpeedY * deltaTime;

            // Wall collisions (Left/Right)
            if (_ballX <= 0)
            {
                _ballSpeedX = Math.Abs(_ballSpeedX);
                _ballX = 0;
            }
            else if (_ballX >= GameCanvas.ActualWidth - _ball.Width)
            {
                _ballSpeedX = -Math.Abs(_ballSpeedX);
                _ballX = GameCanvas.ActualWidth - _ball.Width;
            }

            // Wall collisions (Top)
            if (_ballY <= 0)
            {
                _ballSpeedY = Math.Abs(_ballSpeedY);
                _ballY = 0;
            }
            else
            {
                double paddleTop = Canvas.GetTop(_paddle);
                double ballLeft = _ballX;
                double ballRight = _ballX + _ball.Width;
                double paddleLeft = _paddleX;
                double paddleRight = _paddleX + _paddle.Width;
                bool hitsPaddle = _ballSpeedY > 0 &&
                                  _ballY + _ball.Height >= paddleTop &&
                                  _ballY <= paddleTop + _paddle.Height &&
                                  ballRight >= paddleLeft &&
                                  ballLeft <= paddleRight;

                if (hitsPaddle)
                {
                    BounceOffPaddle();
                    _ballY = paddleTop - _ball.Height;
                }
                else if (_ballY >= GameCanvas.ActualHeight - _ball.Height)
                {
                    _isGameOver = true;
                }
            }

            Canvas.SetLeft(_ball, _ballX);
            Canvas.SetTop(_ball, _ballY);
        }

        private void BounceOffPaddle()
        {
            if (_ball == null || _paddle == null) return;

            double paddleCenter = _paddleX + _paddle.Width / 2;
            double ballCenter = _ballX + _ball.Width / 2;
            double offset = (ballCenter - paddleCenter) / (_paddle.Width / 2);
            offset = Math.Clamp(offset, -1, 1);

            double speed = Math.Sqrt(_ballSpeedX * _ballSpeedX + _ballSpeedY * _ballSpeedY);
            double angle = offset * MaxPaddleBounceAngle;

            _ballSpeedX = speed * Math.Sin(angle);
            _ballSpeedY = -speed * Math.Cos(angle);
        }

        private void CheckCollisions()
        {
            if (_ball == null || GameCanvas.ActualWidth <= 0 || GameCanvas.ActualHeight <= 0)
                return;

            for (int i = _bricks.Count - 1; i >= 0; i--)
            {
                var brick = _bricks[i];
                double brickLeft = double.Parse(Canvas.GetLeft(brick).ToString());
                double brickTop = double.Parse(Canvas.GetTop(brick).ToString());

                if (_ballX < brickLeft + brick.Width &&
                    _ballX + _ball.Width > brickLeft &&
                    _ballY < brickTop + brick.Height &&
                    _ballY + _ball.Height > brickTop)
                {
                    double ballCenterX = _ballX + _ball.Width / 2;
                    double ballCenterY = _ballY + _ball.Height / 2;

                    double distLeft = ballCenterX - brickLeft;
                    double distRight = (brickLeft + brick.Width) - ballCenterX;
                    double distTop = ballCenterY - brickTop;
                    double distBottom = (brickTop + brick.Height) - ballCenterY;

                    double minDistance = Math.Min(Math.Min(distLeft, distRight), Math.Min(distTop, distBottom));

                    if (minDistance == distLeft) 
                    {
                        _ballSpeedX = -Math.Abs(_ballSpeedX);
                        _ballX = brickLeft - _ball.Width;
                    }
                    else if (minDistance == distRight) 
                    {
                        _ballSpeedX = Math.Abs(_ballSpeedX);
                        _ballX = brickLeft + brick.Width;
                    }
                    else if (minDistance == distTop) 
                    {
                        _ballSpeedY = Math.Abs(_ballSpeedY);
                        _ballY = brickTop - _ball.Height;
                    }
                    else if (minDistance == distBottom) 
                    {
                        _ballSpeedY = -Math.Abs(_ballSpeedY);
                        _ballY = brickTop + brick.Height;
                    }

                    GameCanvas.Children.Remove(brick);
                    _bricks.RemoveAt(i);
                    _score += 10;
                    ScoreText.Text = $"Score: {_score}";
                }
            }
        }

        private bool CheckGameOver()
        {
            return _isGameOver;
        }

        private void StartWinCelebration()
        {
            _hasWon = true;
            _celebrationTime = 0;
            _fireworkSpawnTimer = 0;

            if (_ball != null)
                _ball.Visibility = Visibility.Collapsed;
            if (_paddle != null)
                _paddle.Visibility = Visibility.Collapsed;

            _winText = new TextBlock
            {
                Text = $"You Win! Score: {_score}",
                Foreground = Brushes.White,
                FontSize = 32,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(_winText, 250);
            Canvas.SetTop(_winText, 280);
            GameCanvas.Children.Add(_winText);

            LaunchRocket();
        }

        private void UpdateFireworks(double deltaTime)
        {
            if (GameCanvas.ActualWidth <= 0 || GameCanvas.ActualHeight <= 0)
                return;

            _celebrationTime += deltaTime;
            _fireworkSpawnTimer += deltaTime;

            if (_celebrationTime < 8 && _fireworkSpawnTimer >= 0.35)
            {
                _fireworkSpawnTimer = 0;
                LaunchRocket();
            }

            for (int i = _rockets.Count - 1; i >= 0; i--)
            {
                var rocket = _rockets[i];
                rocket.Y += rocket.VelocityY * deltaTime;
                Canvas.SetLeft(rocket.Shape, rocket.X);
                Canvas.SetTop(rocket.Shape, rocket.Y);

                if (rocket.Y <= rocket.ExplodeY)
                {
                    Explode(rocket.X, rocket.Y, rocket.Color);
                    GameCanvas.Children.Remove(rocket.Shape);
                    _rockets.RemoveAt(i);
                }
            }

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var particle = _particles[i];
                particle.VelocityY += 220 * deltaTime;
                particle.X += particle.VelocityX * deltaTime;
                particle.Y += particle.VelocityY * deltaTime;
                particle.Life -= deltaTime;

                particle.Shape.Opacity = Math.Max(0, particle.Life / particle.MaxLife);
                Canvas.SetLeft(particle.Shape, particle.X);
                Canvas.SetTop(particle.Shape, particle.Y);

                if (particle.Life <= 0)
                {
                    GameCanvas.Children.Remove(particle.Shape);
                    _particles.RemoveAt(i);
                }
            }
        }

        private void LaunchRocket()
        {
            double canvasWidth = GameCanvas.ActualWidth > 0 ? GameCanvas.ActualWidth : 800;
            double canvasHeight = GameCanvas.ActualHeight > 0 ? GameCanvas.ActualHeight : 560;
            Brush[] colors = {
                Brushes.Gold, Brushes.OrangeRed, Brushes.Cyan,
                Brushes.Yellow, Brushes.Magenta, Brushes.White, Brushes.Lime
            };
            var color = colors[_random.Next(colors.Length)];
            double x = 80 + _random.NextDouble() * Math.Max(40, canvasWidth - 160);
            double explodeY = 60 + _random.NextDouble() * 160;

            var shape = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = color
            };
            Canvas.SetLeft(shape, x);
            Canvas.SetTop(shape, canvasHeight - 10);
            GameCanvas.Children.Add(shape);

            _rockets.Add(new FireworkRocket
            {
                Shape = shape,
                X = x,
                Y = canvasHeight - 10,
                VelocityY = -280 - _random.NextDouble() * 80,
                ExplodeY = explodeY,
                Color = color
            });
        }

        private void Explode(double x, double y, Brush color)
        {
            int count = 36 + _random.Next(16);
            for (int i = 0; i < count; i++)
            {
                double angle = _random.NextDouble() * Math.PI * 2;
                double speed = 60 + _random.NextDouble() * 160;
                double size = 3 + _random.NextDouble() * 3;
                double life = 0.8 + _random.NextDouble() * 0.7;

                var shape = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = _random.NextDouble() < 0.25 ? Brushes.White : color
                };
                Canvas.SetLeft(shape, x);
                Canvas.SetTop(shape, y);
                GameCanvas.Children.Add(shape);

                _particles.Add(new FireworkParticle
                {
                    Shape = shape,
                    X = x,
                    Y = y,
                    VelocityX = Math.Cos(angle) * speed,
                    VelocityY = Math.Sin(angle) * speed,
                    Life = life,
                    MaxLife = life
                });
            }
        }

        private sealed class FireworkRocket
        {
            public Ellipse Shape { get; set; } = null!;
            public double X { get; set; }
            public double Y { get; set; }
            public double VelocityY { get; set; }
            public double ExplodeY { get; set; }
            public Brush Color { get; set; } = Brushes.Gold;
        }

        private sealed class FireworkParticle
        {
            public Ellipse Shape { get; set; } = null!;
            public double X { get; set; }
            public double Y { get; set; }
            public double VelocityX { get; set; }
            public double VelocityY { get; set; }
            public double Life { get; set; }
            public double MaxLife { get; set; }
        }

        private void RestartButton_Click(object? sender, RoutedEventArgs e)
        {
            CompositionTarget.Rendering -= GameLoop;
            InitializeGame();
        }

        private void GameCanvas_MouseMove(object? sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_paddle == null || GameCanvas.ActualWidth <= 0) return;

            Point mousePos = e.GetPosition(GameCanvas);
            double x = mousePos.X - (_paddle.Width / 2);

            if (x < 0) x = 0;
            if (x > GameCanvas.ActualWidth - _paddle.Width) x = GameCanvas.ActualWidth - _paddle.Width;

            _paddleX = x;
            Canvas.SetLeft(_paddle, _paddleX);
        }
    }
}
