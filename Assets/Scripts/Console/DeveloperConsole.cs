using System;
using System.Collections.Generic;
using System.Linq;

namespace Console
{
    public class DeveloperConsole
    {
        private readonly IEnumerable<IConsoleCommand> commands;
        public DeveloperConsole(IEnumerable<IConsoleCommand> commands)
        {
            this.commands = commands;
        }

        List<string> list = new List<string>();
        public void ProcessCommand(string inputValue)
        {
            if (string.IsNullOrEmpty(inputValue)) return;

            string[] inputSplit = inputValue.Split(' ');

            string commandInput = inputSplit[0];
            string[] args = inputSplit.Skip(1).ToArray();

            list.Clear();
            foreach (var arg in args)
            {
                if (!string.IsNullOrEmpty(arg))
                {
                    list.Add(arg);
                }
            }
            if (args.Length < 1 || string.IsNullOrEmpty(args[^1]))
                list.Add("");

            args = list.ToArray();


            ProcessCommand(commandInput, args);
        }

        public void ProcessCommand(string commandInput, string[] args)
        {
            if (TryProcessEvadeBuiltInCommand(commandInput, args))
            {
                return;
            }

            bool processed = false;
            foreach (var command in commands)
            {
                if (!commandInput.Equals(command.CommandWord, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (command.Process(args))
                {
                    DeveloperConsoleUI.Instance.AddMessageToConsole("<b>></b> " + commandInput + " " + string.Join(' ', args));
                    return;
                }
                else
                {
                    processed = true;
                }
            }
            if (!processed)
                DeveloperConsoleUI.Instance.AddMessageToConsole("<color=yellow>Console : Command not found</color>");
        }

        private static bool TryProcessEvadeBuiltInCommand(string commandInput, string[] args)
        {
            if (commandInput.Equals("evade_hitbox", StringComparison.OrdinalIgnoreCase))
            {
                bool nextState = !Evade.EvadeChaserVisual.DrawServerHitboxPill;
                if (args != null && args.Length > 0 && !string.IsNullOrEmpty(args[0]))
                {
                    string arg = args[0].Trim();
                    if (arg == "1" || arg.Equals("true", StringComparison.OrdinalIgnoreCase) || arg.Equals("on", StringComparison.OrdinalIgnoreCase))
                    {
                        nextState = true;
                    }
                    else if (arg == "0" || arg.Equals("false", StringComparison.OrdinalIgnoreCase) || arg.Equals("off", StringComparison.OrdinalIgnoreCase))
                    {
                        nextState = false;
                    }
                }

                Evade.EvadeChaserVisual.DrawServerHitboxPill = nextState;
                if (DeveloperConsoleUI.Instance != null)
                {
                    DeveloperConsoleUI.Instance.AddMessageToConsole("<b>></b> " + commandInput + " " + string.Join(' ', args));
                    DeveloperConsoleUI.Instance.AddMessageToConsole($"Evade server hitbox pill debug draw: {(nextState ? "ON" : "OFF")}");
                }

                return true;
            }

            if (commandInput.Equals("evade_killcam", StringComparison.OrdinalIgnoreCase))
            {
                bool nextState = !Evade.EvadeKillcamPlayer.KillcamEnabled;
                if (args != null && args.Length > 0 && !string.IsNullOrEmpty(args[0]))
                {
                    string arg = args[0].Trim();
                    if (arg == "1" || arg.Equals("true", StringComparison.OrdinalIgnoreCase) || arg.Equals("on", StringComparison.OrdinalIgnoreCase))
                    {
                        nextState = true;
                    }
                    else if (arg == "0" || arg.Equals("false", StringComparison.OrdinalIgnoreCase) || arg.Equals("off", StringComparison.OrdinalIgnoreCase))
                    {
                        nextState = false;
                    }
                }

                Evade.EvadeKillcamPlayer.KillcamEnabled = nextState;
                if (DeveloperConsoleUI.Instance != null)
                {
                    DeveloperConsoleUI.Instance.AddMessageToConsole("<b>></b> " + commandInput + " " + string.Join(' ', args));
                    DeveloperConsoleUI.Instance.AddMessageToConsole($"Evade nextbot killcam: {(nextState ? "ON" : "OFF")}");
                }

                return true;
            }

            return false;
        }
    }
}
