using System;
using System.CommandLine;
using System.CommandLine.Invocation;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;



var createRspCommand = new Command("create-rsp", "Create a response file with a pre-built command");
createRspCommand.SetHandler(() =>
{
    Console.WriteLine("Creating a response file for bundle CLI");

    string output;
    while (true)
    {
        Console.Write("Enter output directory (--output or -o): ");
        output = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(output))
        {
            Console.WriteLine("Error: Output directory cannot be empty.");
            continue;
        }
        break;
    }

    string inputLangs;
    while (true)
    {
        Console.Write("Enter programming languages (--languages or -l) separated by spaces, or 'all' for all languages: ");
        inputLangs = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(inputLangs))
        {
            Console.WriteLine("Error: Languages cannot be empty.");
            continue;
        }
        break;
    }

    string includeSubfolders = "";
    while (true)
    {
        Console.Write("Include subfolders? (--include-subfolders or -s) (yes/no) [default=true]: ");
        string input = Console.ReadLine()?.Trim().ToLower();
        if (string.IsNullOrEmpty(input) || input == "yes") { includeSubfolders = ""; break; }
        if (input == "no") { includeSubfolders = "--include-subfolders false"; break; }
        Console.WriteLine("Invalid input. Please enter 'yes' or 'no'.");
    }

    string note = "";
    while (true)
    {
        Console.Write("Include source note (--note or -n)? (yes/no): ");
        string input = Console.ReadLine()?.Trim().ToLower();
        if (input == "yes") { note = "--note"; break; }
        if (input == "no") { note = ""; break; }
        Console.WriteLine("Invalid input. Please enter 'yes' or 'no'.");
    }

    string sortOption = "";
    while (true)
    {
        Console.Write("Sort files by (--sort or -t) [name/type, default=name]: ");
        string sort = Console.ReadLine()?.Trim().ToLower();
        if (string.IsNullOrWhiteSpace(sort) || sort == "name") { sortOption = ""; break; }
        if (sort == "type") { sortOption = "--sort type"; break; }
        Console.WriteLine("Invalid input. Please enter 'name' or 'type'.");
    }

    string removeEmpty = "";
    while (true)
    {
        Console.Write("Remove empty lines (--remove-empty-lines or -r)? (yes/no): ");
        string input = Console.ReadLine()?.Trim().ToLower();
        if (input == "yes") { removeEmpty = "--remove-empty-lines"; break; }
        if (input == "no") { removeEmpty = ""; break; }
        Console.WriteLine("Invalid input. Please enter 'yes' or 'no'.");
    }

    Console.Write("Author name (--author or -a, leave empty if not needed): ");
    string authorInput = Console.ReadLine();
    string authorOption = !string.IsNullOrWhiteSpace(authorInput) ? $"--author \"{authorInput}\"" : "";

    string rspFileName = "bundle.rsp";
    using (var writer = new StreamWriter(rspFileName))
    {
        writer.WriteLine($"bundle -o \"{output}\" -l {inputLangs} {includeSubfolders} {note} {sortOption} {removeEmpty} {authorOption}");
    }

    Console.WriteLine($"Response file created successfully: {rspFileName}");
    Console.WriteLine($"To run the command, use: fib.exe @{rspFileName}");
});

var bundleCommand = new Command("bundle", "Package project files");

var langsOption = new Option<string[]>(
    "--language",
    description: "List of languages (or 'all' for all supported languages)")
{
    IsRequired = true,
    AllowMultipleArgumentsPerToken = true,
    Arity = ArgumentArity.OneOrMore
};
langsOption.AddAlias("-l");

var outputOption = new Option<string>(
    "--output",
    description: "Bundle output file name or full path")
{ IsRequired = true };
outputOption.AddAlias("-o");

var removeEmptyOption = new Option<bool>(
    "--remove-empty-lines",
    "Remove empty lines from source files before bundling");
removeEmptyOption.AddAlias("-r");

var noteOption = new Option<bool>(
    "--note",
    "Include source file note (filename + relative path) in the bundle");
noteOption.AddAlias("-n");

var sortOption = new Option<string>(
    "--sort",
    description: "Sort files by name or type (default - name)");
sortOption.SetDefaultValue("name");
sortOption.AddAlias("-t");

var authorOption = new Option<string>(
    "--author",
    description: "Add the name of the file creator as a comment"
    );
authorOption.AddAlias("-a");

var subfoldersOption = new Option<bool>(
    "--include-subfolders",
    description: "Whether to include subfolders or not");
subfoldersOption.SetDefaultValue(true);
subfoldersOption.AddAlias("-s");

bundleCommand.AddOption(langsOption);
bundleCommand.AddOption(outputOption);
bundleCommand.AddOption(removeEmptyOption);
bundleCommand.AddOption(noteOption);
bundleCommand.AddOption(sortOption);
bundleCommand.AddOption(authorOption);
bundleCommand.AddOption(subfoldersOption);


bundleCommand.SetHandler(
    (string[] languages, string output, bool removeEmptyLines, bool addNote, string sortBy, string author, bool subfolders) =>
    {
        var languageExtensions = new Dictionary<string, string[]>
        {
            { "python", new[] { ".py" } },
            { "javascript", new[] { ".js" } },
            { "typescript", new[] { ".ts" } },
            { "csharp", new[] { ".cs" } },
            { "java", new[] { ".java" } },
            { "cpp", new[] { ".cpp", ".h", ".hpp", ".cxx" } },
            { "c", new[] { ".c", ".h" } },
            { "php", new[] { ".php" } },
            { "html", new[] { ".html", ".htm" } },
            { "css", new[] { ".css" } },
            { "xml", new[] { ".xml" } }
        };

        var excludedFolders = new[] { "bin", "obj", "Debug", "Release", "__pycache__", "node_modules", "build", "dist", "vendor" };

        if (languages.Length == 0)
        {
            Console.WriteLine("Error: No language specified.");
            return;
        }

        // Normalize and handle "all"
        var selectedLanguages = languages.Select(l => l.Trim().ToLower()).ToList();
        if (selectedLanguages.Contains("all"))
            selectedLanguages = languageExtensions.Keys.ToList();

        // Validate
        var invalidLangs = selectedLanguages.Except(languageExtensions.Keys).ToList();
        if (invalidLangs.Any())
        {
            Console.WriteLine($"Error: Unsupported language(s): {string.Join(", ", invalidLangs)}");
            return;
        }

        // Collect files
        var bundledFiles = new List<string>();
        foreach (var lang in selectedLanguages)
        {
            var allowedExt = languageExtensions[lang];
            var searchOption = subfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

            string[] files;
            try
            {
                files = Directory.GetFiles(Directory.GetCurrentDirectory(), "*.*", searchOption)
                    .Where(f => allowedExt.Contains(Path.GetExtension(f).ToLower()) &&
                                !excludedFolders.Any(folder => f.ToLower().Contains(Path.DirectorySeparatorChar + folder + Path.DirectorySeparatorChar)))
                    .ToArray();
            }
            catch (UnauthorizedAccessException)
            {
                Console.WriteLine($"Warning: Skipping inaccessible folder for language '{lang}'");
                files = Array.Empty<string>();
            }

            if (!files.Any())
                Console.WriteLine($"Warning: No files found for language '{lang}'");
            else
                bundledFiles.AddRange(files);
        }

        if (!bundledFiles.Any())
        {
            Console.WriteLine("Error: No files found. Aborting.");
            return;
        }

        if (sortBy != "type" && sortBy != "name")
        {
            Console.WriteLine("Error: Invalid value. Sort accepts 'name' or 'type' only");
            return;
        }
        // Write bundle
        try
        {
            List<string> files = sortBy == "type"
            ? bundledFiles.OrderBy(f => Path.GetExtension(f).ToLower()).ToList()
            : bundledFiles.OrderBy(f => Path.GetFileName(f).ToLower()).ToList();

            using var writer = new StreamWriter(output);
            if (!string.IsNullOrWhiteSpace(author))
            {
                writer.WriteLine($"// written by {author}");
            }
            foreach (var file in files)
            {
                var content = File.ReadAllText(file);

                if (removeEmptyLines)
                {
                    content = string.Join(
                        Environment.NewLine,
                        content.Split(Environment.NewLine)
                               .Where(line => !string.IsNullOrWhiteSpace(line))
                    );
                }

                if (addNote)
                {
                    writer.WriteLine($"// File: {Path.GetRelativePath(Directory.GetCurrentDirectory(), file)}");
                }

                writer.WriteLine(content);
                writer.WriteLine(); // extra empty line between files
            }

            Console.WriteLine($"Bundle created successfully: {Path.GetFullPath(output)}");
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.WriteLine($"Error: You don't have permission to write to the file '{output}'. {ex.Message}");
        }
        catch (DirectoryNotFoundException ex)
        {
            Console.WriteLine($"Error: The directory for the output file '{output}' was not found. {ex.Message}");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"I/O Error while writing the bundle: {ex.Message}");
        }
        catch (System.Security.SecurityException ex)
        {
            Console.WriteLine($"Security error: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error writing bundle: {ex.Message}");
        }

    },
    langsOption, outputOption, removeEmptyOption, noteOption, sortOption, authorOption, subfoldersOption);

var rootCommand = new RootCommand("Root Command for bundle CLI");
rootCommand.AddCommand(bundleCommand);
rootCommand.AddCommand(createRspCommand);

await rootCommand.InvokeAsync(args);


