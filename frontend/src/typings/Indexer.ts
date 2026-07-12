import DownloadProtocol from 'DownloadClient/DownloadProtocol';
import Provider from './Provider';

interface Indexer extends Provider {
  enableRss: boolean;
  enableAutomaticSearch: boolean;
  enableInteractiveSearch: boolean;
  supportsRss: boolean;
  supportsSearch: boolean;
  protocol: DownloadProtocol;
  priority: number;
  downloadClientId: number;
  exclusiveForTags: boolean;
  tags: number[];
}

export default Indexer;
