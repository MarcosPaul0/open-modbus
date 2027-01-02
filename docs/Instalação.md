# Instalar o OpenModbus

[English](Installation.md)

Baixe o pacote do seu sistema na página de [releases](https://github.com/MarcosPaul0/open-modbus/releases). Só há pacotes para computadores x64. Não é preciso instalar o .NET.

## Conferir o arquivo

Os pacotes não têm assinatura digital. Compare o SHA-256 do arquivo com o que está em `SHA256SUMS.txt`, na mesma página:

- Windows, no PowerShell: `Get-FileHash .\OpenModbus-1.0.0-x64-setup.exe`
- Linux: `sha256sum --check --ignore-missing SHA256SUMS.txt`

## Windows 10 e 11

1. Abra `OpenModbus-1.0.0-x64-setup.exe`. Ele instala só para o seu usuário e não pede administrador.
2. O Windows mostra "O Windows protegeu o computador", porque o programa não tem assinatura. Se o SHA-256 estiver correto, clique em **Mais informações** e depois em **Executar assim mesmo**.

Para remover, use a lista de aplicativos instalados nas configurações do Windows.

## Debian, Ubuntu e derivados

```bash
sudo apt install ./openmodbus_1.0.0_amd64.deb
```

Para remover: `sudo apt remove openmodbus`.

## Outras distribuições Linux

```bash
chmod +x OpenModbus-1.0.0-x86_64.AppImage
./OpenModbus-1.0.0-x86_64.AppImage
```

Para remover, desative "Iniciar com o sistema" nas configurações e apague o arquivo. Se mover ou renomear o arquivo, desative e ative "Iniciar com o sistema" de novo.

## Porta serial no Linux

O Modbus RTU precisa de acesso à porta serial. Adicione seu usuário ao grupo dono dela, depois encerre a sessão e entre de novo:

- Debian, Ubuntu e Fedora: `sudo usermod -aG dialout $USER`
- Arch e Manjaro: `sudo usermod -aG uucp $USER`

## Atualizar

Saia do OpenModbus, pela janela ou pelo ícone da bandeja, e instale a versão nova por cima da antiga. As conexões, as variáveis e os alertas continuam lá.

O nome do AppImage inclui a versão: depois de atualizar, desative e ative "Iniciar com o sistema" de novo.

Eles também ficam quando você remove o OpenModbus. Para apagá-los, apague a pasta `%APPDATA%\OpenModbus` no Windows ou `~/.config/OpenModbus` no Linux.
