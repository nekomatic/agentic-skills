using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Example.MonoGameLoop;

internal sealed class FixedStepGame : Game
{
    private const double FixedStepSeconds = 1.0 / 60.0;
    private const double MaxFrameDeltaSeconds = 0.1;

    private readonly GraphicsDeviceManager _graphics;
    private SpriteBatch? _spriteBatch;
    private KeyboardState _previousKeyboard;
    private double _accumulator;
    private Vector2 _previousPosition = new(100f, 100f);
    private Vector2 _currentPosition = new(100f, 100f);
    private Vector2 _velocity = new(120f, 0f);

    internal FixedStepGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(FixedStepSeconds);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        KeyboardState currentKeyboard = Keyboard.GetState();
        if (currentKeyboard.IsKeyDown(Keys.Escape) && !_previousKeyboard.IsKeyDown(Keys.Escape))
        {
            Exit();
        }

        double frameDelta = Math.Clamp(gameTime.ElapsedGameTime.TotalSeconds, 0.0, MaxFrameDeltaSeconds);
        _accumulator += frameDelta;

        while (_accumulator >= FixedStepSeconds)
        {
            _previousPosition = _currentPosition;
            _currentPosition += _velocity * (float)FixedStepSeconds;
            _accumulator -= FixedStepSeconds;
        }

        _previousKeyboard = currentKeyboard;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.CornflowerBlue);

        if (_spriteBatch is not null)
        {
            float alpha = (float)Math.Clamp(_accumulator / FixedStepSeconds, 0.0, 1.0);
            _ = Vector2.Lerp(_previousPosition, _currentPosition, alpha);

            _spriteBatch.Begin(SpriteSortMode.Texture, BlendState.AlphaBlend);
            // Draw batched sprites here with zero per-frame allocations.
            _spriteBatch.End();
        }

        base.Draw(gameTime);
    }
}
