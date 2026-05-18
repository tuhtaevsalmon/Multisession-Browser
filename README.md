# Multisession Browser

<div align="center">

[![GitHub License](https://img.shields.io/github/license/tuhtaevsalmon/Multisession-Browser?style=flat-square)](LICENSE)
[![GitHub Stars](https://img.shields.io/github/stars/tuhtaevsalmon/Multisession-Browser?style=flat-square)](https://github.com/tuhtaevsalmon/Multisession-Browser/stargazers)
[![.NET Version](https://img.shields.io/badge/.NET-8.0--windows-512BD4?style=flat-square)](https://dotnet.microsoft.com/download)

**A powerful Windows desktop application for managing multiple browser sessions with advanced proxy and user-agent management**

[Features](#features) • [Installation](#installation) • [Quick Start](#quick-start) • [Project Structure](#project-structure) • [Contributing](#contributing)

</div>

---

## 📋 Overview

**Multisession Browser** is a sophisticated WPF application designed for managing multiple simultaneous browser sessions on Windows. It provides comprehensive tools for handling accounts, proxies, user agents, and browser automation across isolated sessions using Microsoft Edge WebView2.

Perfect for:
- 🔐 Account management and testing
- 🌐 Multi-proxy browsing
- 🛡️ Anti-detection browsing
- 🤖 Automation testing
- 👥 Multiple account management

## ✨ Features

### Core Features
- **Multi-Session Management** - Create and manage multiple isolated browser tabs/sessions
- **Account Management** - Store and manage multiple accounts with login credentials
- **Proxy Support** - Configure individual proxies per session or group
- **User-Agent Management** - Set custom user agents for sessions
- **Group Organization** - Organize accounts into logical groups with shared settings
- **Configuration Persistence** - Auto-save all settings to JSON configuration

### Advanced Features
- **Round-Robin Proxy Assignment** - Automatically distribute proxies across sessions
- **Chromium Proxy Configuration** - Advanced proxy settings support
- **WebView2 Integration** - Modern Chromium-based browser engine
- **MVVM Architecture** - Clean, maintainable code structure
- **Relay Command Pattern** - Responsive UI with proper command handling

## 🚀 Quick Start

### Prerequisites
- Windows 10 / Windows 11
- .NET 8.0 SDK (or Runtime for pre-built version)
- WebView2 Runtime (auto-installs if needed)

### Installation

1. **Clone the repository**
```bash
git clone https://github.com/tuhtaevsalmon/Multisession-Browser.git
cd Multisession-Browser
```

2. **Open the solution**
```bash
# Using Visual Studio
start c#.sln

# Or using dotnet CLI
dotnet build
```

3. **Build the project**
```bash
dotnet build -c Release
```

4. **Run the application**
```bash
dotnet run --project MultiSessionBrowser/MultiSessionBrowser.csproj
```

## 📁 Project Structure

```
MultiSessionBrowser/
├── 📝 *.xaml                        # WPF UI definitions
├── 📜 *.xaml.cs                     # UI Code-behind
├── 🎯 ViewModels/
│   ├── MainWindowViewModel.cs       # Main window logic
│   ├── BrowserGroupViewModel.cs     # Group management
│   ├── BrowserTabViewModel.cs       # Tab/session logic
│   ├── AccountViewModel.cs          # Account model
│   └── ViewModelBase.cs             # Base MVVM class
├── ⚙️ Configuration/
│   ├── BrowserConfig.cs             # Configuration models
│   ├── ConfigStore.cs               # Config persistence (JSON)
│   └── WebViewInit.cs               # WebView2 initialization
├── 🔧 Utilities/
│   ├── WebViewEnvironmentFactory.cs # WebView2 factory
│   ├── ProxyStringHelper.cs         # Proxy parsing
│   ├── ChromiumProxyConfig.cs       # Proxy configuration
│   └── RelayCommand.cs              # MVVM command implementation
└── 📦 bin/, obj/                    # Build outputs

```

## 🛠️ Technology Stack

| Technology | Version | Purpose |
|-----------|---------|---------|
| .NET | 8.0 | Framework |
| WPF | 8.0 | UI Framework |
| WebView2 | 1.0.3912.50+ | Browser Engine |
| C# | 12.0 | Language |

## 🏗️ Architecture

### MVVM Pattern
- **Models**: `BrowserConfig`, `GroupConfig`, `AccountConfig`
- **ViewModels**: `MainWindowViewModel`, `BrowserGroupViewModel`, `BrowserTabViewModel`
- **Views**: XAML UI components

### Key Components

| Component | Responsibility |
|-----------|-----------------|
| `MainWindow` | Primary UI container |
| `MainWindowViewModel` | Session and account orchestration |
| `BrowserTabViewModel` | Individual session/tab management |
| `BrowserGroupViewModel` | Group-level proxy/UA configuration |
| `ConfigStore` | JSON persistence layer |
| `WebViewEnvironmentFactory` | WebView2 lifecycle management |

## 📖 Usage Guide

### Creating a Browser Session

1. **Launch the application** - Creates default "Group 1"
2. **Add an account**:
   - Enter account name, login, password
   - Assign to a group
3. **Configure proxy** (optional):
   - Set proxy in group settings
   - Or use proxy pool with round-robin assignment
4. **Set user-agent** (optional):
   - Select from user-agent pool
   - Or enter custom value
5. **Open in browser** - Click tab to browse

### Managing Proxies

```csharp
// Proxies can be configured at multiple levels:
// 1. Group-level: applies to all accounts in group
// 2. Account-level: overrides group proxy
// 3. Pool-level: select from predefined proxy list
```

### Bulk Import

Configurations are auto-saved to:
```
%APPDATA%/Multisession-Browser/config.json
```

Edit manually or programmatically for bulk import.

## 🔑 Configuration File Example

```json
{
  "browserTitle": "My Browser",
  "proxyPool": [
    "http://proxy1.com:8080",
    "http://proxy2.com:8080"
  ],
  "userAgentPool": [
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64)...",
    "Mozilla/5.0 (X11; Linux x86_64)..."
  ],
  "groups": [
    {
      "groupId": "group-1",
      "name": "Social Media",
      "proxy": "http://proxy1.com:8080",
      "userAgent": "Mozilla/5.0...",
      "accounts": [
        {
          "accountId": "acc-1",
          "name": "Account 1",
          "login": "user@example.com",
          "password": "***",
          "notes": "Main account"
        }
      ]
    }
  ]
}
```

## 🚦 Getting Started with Development

### Prerequisites
- Visual Studio 2022+ or VS Code with C# support
- .NET 8.0 SDK
- Optional: WebView2 SDK for advanced development

### Build Locally

```bash
# Clone repository
git clone https://github.com/tuhtaevsalmon/Multisession-Browser.git
cd Multisession-Browser

# Restore dependencies
dotnet restore

# Build Debug
dotnet build

# Build Release
dotnet build -c Release

# Run tests (if applicable)
dotnet test
```

### Development Workflow

1. **Create feature branch**: `git checkout -b feature/my-feature`
2. **Make changes** following MVVM pattern
3. **Test locally**: `dotnet run`
4. **Commit with clear messages**: `git commit -m "feat: add feature"`
5. **Push and create Pull Request**

## 📋 Features Roadmap

- [ ] Database persistence (SQLite)
- [ ] Cookies/session export-import
- [ ] Headless/API mode
- [ ] Cross-platform support (Electron version)
- [ ] Browser automation scripting
- [ ] Enhanced security (credential encryption)
- [ ] Performance optimizations
- [ ] Unit test coverage

## 🐛 Known Issues & Limitations

- WebView2 Runtime required (auto-installs on first run)
- Windows-only (WPF limitation)
- Single-threaded WebView2 per tab

## 🤝 Contributing

Contributions are welcome! Please follow these steps:

1. **Fork** the repository
2. **Create** a feature branch (`git checkout -b feature/AmazingFeature`)
3. **Commit** your changes (`git commit -m 'Add AmazingFeature'`)
4. **Push** to the branch (`git push origin feature/AmazingFeature`)
5. **Open** a Pull Request

### Code Style
- Follow C# naming conventions (PascalCase for public members)
- Use MVVM pattern for new UI features
- Add XML documentation for public APIs
- Keep methods focused and testable

## 📜 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

## 👨‍💻 Author

**Tuhtaev Salmon** - [GitHub Profile](https://github.com/tuhtaevsalmon)

## 📞 Support & Contact

- 🐛 **Issues**: [GitHub Issues](https://github.com/tuhtaevsalmon/Multisession-Browser/issues)
- 💬 **Discussions**: [GitHub Discussions](https://github.com/tuhtaevsalmon/Multisession-Browser/discussions)
- 📧 **Email**: Open an issue for contact

## 🙏 Acknowledgments

- Microsoft WebView2 team for the excellent browser control
- .NET community for frameworks and tools
- All contributors and users

---

<div align="center">

**⭐ If you found this helpful, please consider giving it a star!**

[⬆ Back to top](#multisession-browser)

</div>
