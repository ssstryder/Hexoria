using System;

namespace Hexoria.Data
{
    public enum GameLanguage { English = 0, PortuguesePortugal = 1 }

    /// <summary>Local presentation only. Rules, saved games and messages keep their original identifiers.</summary>
    public static class Lang
    {
        public static event Action Changed;
        public static bool Pt { get; private set; }

        public static void Set(GameLanguage language)
        {
            bool pt = language == GameLanguage.PortuguesePortugal;
            if (Pt == pt) return;
            Pt = pt;
            Changed?.Invoke();
        }

        public static string T(string english, string portuguese) => Pt ? portuguese : english;

        // Only pass catalogue strings here. Player names and other free text must stay intact.
        public static string Name(string english) => Pt ? PortugueseName(english) : english;

        public static string PortugueseName(string english) => english switch
        {
            "Timber" => "Madeira",
            "Clay" => "Argila",
            "Grain" => "Trigo",
            "Wool" => "Lã",
            "Ore" => "Minério",
            "Road" => "Estrada",
            "Settlement" => "Povoação",
            "City" => "Cidade",
            "Patrol" => "Patrulha",
            "Levy" => "Tributo",
            "Road Crew" => "Estradas",
            "Windfall" => "Abundância",
            "Landmark" => "Monumento",
            "Take any two resources from the bank." => "Recebe dois recursos à tua escolha do banco.",
            "Build two roads for free." => "Constrói duas estradas gratuitamente.",
            "Move the raiders and rob a player beside them. Three patrols earn the Night Watch." =>
                "Move o ladrão e rouba um recurso a um jogador junto a esse hexágono. Com três patrulhas podes conquistar a Guarda Noturna.",
            "Name a resource. Every other player gives you up to two of it." =>
                "Escolhe um recurso. Cada adversário dá-te até duas unidades desse recurso.",
            "Worth a victory point. It stays secret until you win." => "Vale um ponto de vitória. Mantém esta carta em segredo até ganhares.",
            "Twin Shores" => "Costas Gémeas",
            "Three Bays" => "Três Baías",
            "Heartland" => "Terras Centrais",
            "Broad Reach" => "Vasto Horizonte",
            "Great Continent" => "Grande Continente",
            "Farmland" => "Campos de cultivo",
            "Desert" => "Deserto",
            "Forest" => "Floresta",
            "Mountain" => "Montanha",
            "Pasture" => "Pastagem",
            "Quarry" => "Pedreira",
            "The sails turn above the wheat fields of the Alentejo." => "As velas do moinho giram sobre as searas do Alentejo.",
            "Sheep graze between the dry stone walls of the Beiras." => "Nas Beiras, as ovelhas pastam entre muros de pedra seca.",
            "Wind sculpts the dunes of the Algarve. Nothing grows here for harvest." => "O vento molda as dunas do Algarve. Aqui não se produz nenhum recurso.",
            "Stone pines shade the timber stacks along the coast." => "No pinhal do litoral, a madeira seca à sombra dos pinheiros-mansos.",
            "Stone cairns mark the trail to the ore veins of Serra da Estrela." => "Na serra da Estrela, as mariolas assinalam o trilho até aos filões de minério.",
            "The potters of Corval fire jars from the local red clay." => "Em São Pedro do Corval, os oleiros moldam talhas com a argila vermelha da terra.",
            _ => english
        };
    }
}
