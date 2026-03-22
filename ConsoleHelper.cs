using System;

namespace DataSender
{
    /// <summary>
    /// Utilidades de consola: colores y enmascaramiento de contraseña.
    /// Reemplaza las dependencias de chalk e inquirer del script Node.js.
    /// </summary>
    public static class ConsoleHelper
    {
        /// <summary>
        /// Escribe texto con un color específico en la consola.
        /// </summary>
        public static void WriteColor(string text, ConsoleColor color, bool newLine = true)
        {
            var original = Console.ForegroundColor;
            Console.ForegroundColor = color;
            if (newLine)
                Console.WriteLine(text);
            else
                Console.Write(text);
            Console.ForegroundColor = original;
        }

        /// <summary>
        /// Lee una contraseña de la consola mostrando asteriscos.
        /// Equivalente al type:'password' de inquirer.
        /// </summary>
        public static string ReadPassword()
        {
            var password = "";
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    break;
                }
                if (key.Key == ConsoleKey.Backspace && password.Length > 0)
                {
                    password = password.Substring(0, password.Length - 1);
                    Console.Write("\b \b");
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    password += key.KeyChar;
                    Console.Write("*");
                }
            }
            return password;
        }
    }
}
