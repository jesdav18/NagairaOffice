ARG BASE_IMAGE
FROM ${BASE_IMAGE}
RUN apt-get update && apt-get install -y --no-install-recommends python3 git && rm -rf /var/lib/apt/lists/*
COPY worker.py /opt/nagaira/worker.py
ENTRYPOINT ["/usr/bin/python3", "-I", "/opt/nagaira/worker.py"]
