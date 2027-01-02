# Windows enough to install the application and open its window.
FROM debian:13-slim
RUN dpkg --add-architecture i386 && apt-get update -qq \
  && DEBIAN_FRONTEND=noninteractive apt-get install -qq --no-install-recommends \
    wine wine64 wine32:i386 xvfb xauth xdotool > /dev/null \
  && rm -rf /var/lib/apt/lists/*
RUN useradd --create-home user
USER user
ENV WINEDEBUG=-all WINEDLLOVERRIDES=mshtml= XDG_RUNTIME_DIR=/tmp
RUN Xvfb :8 > /dev/null 2>&1 & sleep 1; DISPLAY=:8 timeout 60 wineboot --init > /dev/null 2>&1; timeout 30 wineserver --wait; \
  wineserver --kill; test -f ~/.wine/system.reg
