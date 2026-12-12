using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BasicSpawner : MonoBehaviour, INetworkRunnerCallbacks
{
    [SerializeField] private int sceneIndex = 2;
    [SerializeField] private NetworkPrefabRef _playerPrefab;
    [SerializeField] private float sensibility = 2f;
    [SerializeField] private float initialYaw = 0f;
    [SerializeField] private float lookLockDuration = 3f;

    private float lookLockTimer;
    public string CurrentRoomCode { get; private set; }

    private Dictionary<PlayerRef, NetworkObject> _spawnedCharacters = new Dictionary<PlayerRef, NetworkObject>();

    public static BasicSpawner Instance { get; private set; }
    private NetworkRunner _runner;
    private Vector2 absoluteCameraLook;
    public Vector2 CurrentCameraLook => absoluteCameraLook;
    private bool _jumpPressed;

    private void Update()
    {
        if (InputController.Instance != null && _runner != null && _runner.ProvideInput)
        {
            if (lookLockTimer > 0f)
            {
                lookLockTimer -= Time.deltaTime;
            }
            else if (Cursor.lockState == CursorLockMode.Locked)
            {
                float lookX = InputController.Instance.GetAxis(InputController.Input.MOUSE_X) * sensibility;
                float lookY = InputController.Instance.GetAxis(InputController.Input.MOUSE_Y) * sensibility;

                absoluteCameraLook.x += lookX;
                absoluteCameraLook.y -= lookY;
                absoluteCameraLook.y = Mathf.Clamp(absoluteCameraLook.y, -80f, 80f);
            }

            if (InputController.Instance.GetButtonDown(InputController.Input.JUMP))
            {
                _jumpPressed = true;
            }
        }
    }

    public void ResetCameraLook()
    {
        absoluteCameraLook = new Vector2(initialYaw, 0f);
        lookLockTimer = lookLockDuration;
    }

    void INetworkRunnerCallbacks.OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (runner.IsServer)
        {
            Vector3 spawnPosition = new Vector3((player.RawEncoded % runner.Config.Simulation.PlayerCount) * 3, 1, 0);
            NetworkObject networkPlayerObject = runner.Spawn(_playerPrefab, spawnPosition, Quaternion.identity, player);
            _spawnedCharacters.Add(player, networkPlayerObject);
        }
    }

    void INetworkRunnerCallbacks.OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (_spawnedCharacters.TryGetValue(player, out NetworkObject networkObject))
        {
            runner.Despawn(networkObject);
            _spawnedCharacters.Remove(player);
        }
    }

    void INetworkRunnerCallbacks.OnInput(NetworkRunner runner, NetworkInput input)
    {
        if (InputController.Instance == null)
        {
            return;
        }

        var data = new NetworkInputData();
        float movX = InputController.Instance.GetAxis(InputController.Input.MOVEMENT_X);
        float movY = InputController.Instance.GetAxis(InputController.Input.MOVEMENT_Y);
        data.move = new Vector2(movX, movY);
        data.look = absoluteCameraLook;

        data.buttons.Set(InputButton.jump, _jumpPressed);
        _jumpPressed = false;

        data.buttons.Set(InputButton.run, InputController.Instance.GetButton(InputController.Input.RUN));
        data.buttons.Set(InputButton.grab, InputController.Instance.GetButton(InputController.Input.GRAB));
        data.buttons.Set(InputButton.rest, InputController.Instance.GetButton(InputController.Input.REST));
        data.buttons.Set(InputButton.rotateder, InputController.Instance.GetButton(InputController.Input.ROTATEDER));
        data.buttons.Set(InputButton.rotateizq, InputController.Instance.GetButton(InputController.Input.ROTATEIZQ));
        if (BoxSealing.IsActive)
        {
            data.move = Vector2.zero;
            data.buttons = default;
        }
        input.Set(data);
    }

    void INetworkRunnerCallbacks.OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }

    void INetworkRunnerCallbacks.OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        if (runner != null && runner.gameObject != null)
        {
            Destroy(runner.gameObject);
        }
        _runner = null;
        _spawnedCharacters.Clear();
        InputController.Instance.ChangeGameMode(InputMode.Menu);
    }

    void INetworkRunnerCallbacks.OnConnectedToServer(NetworkRunner runner) { }
    void INetworkRunnerCallbacks.OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    void INetworkRunnerCallbacks.OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    void INetworkRunnerCallbacks.OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    void INetworkRunnerCallbacks.OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    void INetworkRunnerCallbacks.OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    void INetworkRunnerCallbacks.OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    void INetworkRunnerCallbacks.OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }

    void INetworkRunnerCallbacks.OnSceneLoadDone(NetworkRunner runner)
    {
        ResetCameraLook();
    }

    void INetworkRunnerCallbacks.OnSceneLoadStart(NetworkRunner runner) { }
    void INetworkRunnerCallbacks.OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    void INetworkRunnerCallbacks.OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    void INetworkRunnerCallbacks.OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
    void INetworkRunnerCallbacks.OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    async void StartGame(GameMode mode, string roomCode, int sceneToLoad, string regionCode = "")
    {
        if (_runner != null)
        {
            return;
        }

        CurrentRoomCode = roomCode;
        string regionLabel = "Auto";
        if (!string.IsNullOrEmpty(regionCode))
        {
            regionLabel = regionCode;
        }
        Debug.Log("joining to: " + CurrentRoomCode + " in region: " + regionLabel);

        GameObject runnerObj = new GameObject("NetworkRunner_Instance");
        DontDestroyOnLoad(runnerObj);

        _runner = runnerObj.AddComponent<NetworkRunner>();
        _runner.ProvideInput = true;
        _runner.AddCallbacks(this);

        var scene = SceneRef.FromIndex(sceneToLoad);
        var sceneInfo = new NetworkSceneInfo();
        if (scene.IsValid)
        {
            sceneInfo.AddSceneRef(scene, LoadSceneMode.Single);
        }

        var sessionProps = new Dictionary<string, SessionProperty>();
        var customSettings = Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings;
        customSettings.FixedRegion = regionCode;

        var result = await _runner.StartGame(new StartGameArgs()
        {
            GameMode = mode,
            SessionName = roomCode,
            Scene = sceneInfo,
            SessionProperties = sessionProps,
            SceneManager = runnerObj.AddComponent<NetworkSceneManagerDefault>(),
            PlayerCount = 4,
            CustomPhotonAppSettings = customSettings
        });

        if (!result.Ok)
        {
            Debug.LogWarning($"Couldnt connect to: '{roomCode}'. Reason: {result.ShutdownReason}");
            if (runnerObj != null)
            {
                Destroy(runnerObj);
            }
            _runner = null;
            return;
        }

        ResetCameraLook();
        InputController.Instance.ChangeGameMode(InputMode.Gameplay);
    }

    private string GenerateRoomCode()
    {
        string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        string numbers = "1234567890";
        string code = "";
        for (int i = 0; i < 2; i++)
        {
            code += letters[UnityEngine.Random.Range(0, letters.Length)];
        }
        for (int i = 0; i < 2; i++)
        {
            code += numbers[UnityEngine.Random.Range(0, numbers.Length)];
        }
        return code;
    }

    public void HostGame(int sceneToLoad, string regionCode = "")
    {
        string code = GenerateRoomCode();
        StartGame(GameMode.Host, code, sceneToLoad, regionCode);
        string nombreRegion = "Auto";
        if (!string.IsNullOrEmpty(regionCode))
        {
            nombreRegion = regionCode;
        }
        Debug.Log("match code: " + code);
        Debug.Log("Region: " + nombreRegion);
    }

    public void JoinGame(string code, string regionCode = "")
    {
        StartGame(GameMode.Client, code, sceneIndex, regionCode);
    }

    public void StartSinglePlayer(int sceneToLoad)
    {
        StartGame(GameMode.Single, "Offline", sceneToLoad, "");
    }
}